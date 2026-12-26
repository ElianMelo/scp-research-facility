using System.Collections;
using UnityEngine;
using float4 = Unity.Mathematics.float4;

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
        // The desk's own light, on whoever comes up to it: enough to see the folds of its clothes by, and that there is a face in the hood.
        var glow = Lamp("Desk", Monitor + Vector3.up * 0.15f, new Color(0.66f, 0.82f, 0.68f), 3.2f, 0f, OnlyThem);
        // And what the hall leaves on its shoulders and its hood, from behind.
        var edge = Lamp("Edge", way.In(0.2f) + Vector3.up * 2.1f, new Color(0.62f, 0.74f, 0.9f), 2.6f, 0f, OnlyThem);
        yield return Shot(3.6f, (t, u) =>
        {
            level = Smooth(0f, 0.6f, t);
            RoomLight = 0.62f;
            ScreenLight = 0.8f;
            doctor.Live();
            if (At(0f)) { World(0.5f, 0.8f); breathRate = 20f; breathVolume = 0.2f; }
            if (t < 2.25f) Look(Monitor, 0.8f);
            else Look(way.frame + Vector3.up * 1.5f, 0.9f);
            if (At(1.1f)) { Sound(way.frame + Vector3.up * 1.3f, OfficeAudio.Knock(0), 0.7f, 0.92f); World(0.12f, 1f); }
        });

        // ---- it bows: from the hips, a hand on its heart.
        yield return Shot(5.4f, (t, u) =>
        {
            Look(Vector3.Lerp(way.frame + Vector3.up * 1.5f, doctor.Head, 0.7f), 0.8f);
            Zoom(BaseFov - 12f, 2.4f);
            Bow(doctor, t - 0.4f, 34f);
            if (At(1.7f)) Say(evening, "Good evening, doctor.", 0.75f, doctor.Head);
            // Down with the bow, and then up, on to them.
            doctor.Watch(t < 2.2f ? doctor.At + doctor.Forward * 1.6f + Vector3.up * 0.4f : eye, t < 0.5f ? 0f : 0.9f, 0.8f, t < 2.2f ? 0f : 6f);
            if (At(3.4f)) breathRate = 26f;
        });

        // ---- up, and back from it. It comes on as one comes up to a bed.
        var back = Floor(seat - toDoor * 0.95f - ahead * 0.75f, 0.9f);
        var stood = new Vector3(back.x, floorY + 1.62f, back.z);
        var facing = Vector3.ProjectOnPlane(way.frame - stood, Vector3.up).normalized;
        var close = Floor(back + facing * 0.92f, 0.35f);
        close = back + (close - back).normalized * 0.92f;
        if (legs != null) legs.LeaveChair(true, Vector3.ProjectOnPlane(seat + ahead * 0.05f, Vector3.up), 35f);
        glow.transform.position = Vector3.Lerp(stood, new Vector3(Monitor.x, stood.y, Monitor.z), 0.27f) + Vector3.up * 0.06f;
        void Lit(float much)
        {
            glow.intensity = DeskLight * much;
            edge.transform.position = doctor.At - doctor.Forward * 0.55f + Vector3.up * 2.15f - Vector3.Cross(Vector3.up, doctor.Forward) * 0.35f;
            edge.intensity = EdgeLight * much;
            doctor.EyeLight = Mathf.Lerp(0.36f, 1f, Mathf.InverseLerp(1.1f, 3f, Vector3.Distance(eye, doctor.Head)));
        }
        yield return Shot(7.0f, (t, u) =>
        {
            Move(stood, 2.3f);
            Look(doctor.Head, 0.7f);
            Zoom(BaseFov - 2f, 1.5f);
            unsteady = 1.5f;
            Lit(Smooth(0.8f, 4f, t));
            if (At(0.05f)) Sound(OfficeAudio.Scrape(1), 0.3f, 1.25f);
            foreach (float at in new[] { 0.7f, 1.25f, 1.85f }) if (At(at)) Sound(OfficeAudio.Step(0, Mathf.RoundToInt(at * 7f)), 0.28f, 1.05f);
            if (t > 0.7f && !doctor.Walk(close, "Stroll", 0.56f, 150f, true)) Tread(doctor);
            else if (t > 1.5f) { doctor.Act("StandFolded", 0f, 0.8f, 0.7f); doctor.Turn(eye, 70f); doctor.Live(0.8f); }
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
            Lit(1f);
            if (!doctor.Walk(close, "Stroll", 0.5f, 150f, true)) Tread(doctor);
            else { doctor.Act("StandFolded", 0f, 0.7f, 0.7f); doctor.Turn(eye, 70f); }
            // It bends to them. Down to the chest, up to the throat, and then it holds quite still, breathing in.
            float over = 5f * Smooth(0.5f, 2.0f, t) + 6f * Smooth(2.6f, 4.0f, t);
            doctor.Stoop(over + 0.5f * Mathf.Sin(t * 1.4f), 3f * Smooth(1f, 2.4f, t) - 5f * Smooth(2.8f, 4.2f, t));
            var where = t < 1.7f ? eye + Vector3.down * 0.55f : t < 3.1f ? eye + Vector3.down * 0.18f : eye;
            doctor.Watch(where, 1f, 0.8f, 8f + 13f * Smooth(1.2f, 3f, t));
            if (t > 3.4f && t < 4.9f) doctor.Rig?.Breathe(4f * Mathf.Sin((t - 3.4f) / 1.5f * Mathf.PI));
            if (At(0.9f)) Say(smell, "Hush.   I can see it in your eyes.", 0.85f, doctor.Head);
            if (At(5.0f)) Say(pestilence, "Pestilence.", 0.8f, doctor.Head);
            heartRate = 116f + 14f * u;
            heartVolume = 0.35f + 0.25f * u;
            tunnel = 0.16f * u;
            unsteady = 1.5f + 0.5f * u;
        });

        // ---- the hand. It is shown to them first, open and empty, as one would to a frightened animal; then it goes to
        // the side of their neck, two fingers out, as a doctor feels for a pulse.
        var from = doctor.At;
        var nearer = back + (from - back).normalized * 0.8f;
        const float touch = 4.05f;
        yield return Shot(5.4f, (t, u) =>
        {
            var to = Vector3.ProjectOnPlane(doctor.Head - eye, Vector3.up).normalized;
            var aside = Vector3.Cross(Vector3.up, to);          // the operator's right, which is its left
            float show = Goes(0.45f, 1.9f, t), go = Goes(2.45f, touch, t);
            // Their eyes go with it, and come back to the mask.
            Look(Vector3.Lerp(doctor.Head + Vector3.down * 0.03f, doctor.Arms != null ? doctor.Arms.At(true) : doctor.Hand(true), 0.42f * Smooth(0.7f, 1.8f, t) * (1f - Smooth(2.7f, 3.7f, t))), 0.7f);
            Zoom(BaseFov - 9f, 2.5f);
            Lit(1f);
            doctor.Stand(Vector3.Lerp(from, nearer, Smooth(2.2f, 3.9f, t)), eye - doctor.At);
            doctor.Stoop(11f + 5f * go + 0.4f * Mathf.Sin(t * 1.4f), -2f - 4f * show);
            doctor.Watch(eye, 1f, 0.6f, 21f - 6f * go);
            if (At(0.55f)) Say(afraid, "Do not be afraid.", 0.85f, doctor.Head, 0.97f);

            var held = eye + to * 0.45f - aside * 0.13f + Vector3.down * 0.135f;
            var turn = eye + to * 0.27f - aside * 0.15f + Vector3.down * 0.17f;
            var neck = eye + to * 0.075f - aside * 0.075f + Vector3.down * 0.175f;
            // One curve through the three, and never quite steady: it is held up by somebody.
            var hand = Vector3.Lerp(Vector3.Lerp(held, turn, go), Vector3.Lerp(turn, neck, go), go);
            hand += (Vector3.up * Mathf.Sin(t * 1.9f) + aside * Mathf.Sin(t * 1.3f + 1f)) * 0.004f * (1f - go);
            var openTo = Vector3.Slerp((Vector3.up * 0.93f - to * 0.24f - aside * 0.07f).normalized, (-to * 0.93f + Vector3.up * 0.33f + aside * 0.12f).normalized, go);
            var palm = Vector3.Slerp((aside * 0.70f - to * 0.62f - Vector3.up * 0.06f).normalized, (aside + Vector3.up * 0.18f).normalized, Smooth(2.4f, 3.7f, t));
            // It opens on its way, and is open before it is there; and it is two fingers before it touches them.
            var shape = HandPose.Lerp(HandPose.Lerp(HandPose.Loose, HandPose.Open, Goes(0.75f, 1.75f, t)), HandPose.Feels, Goes(2.6f, 3.7f, t));
            if (doctor.Arms != null) doctor.Arms.Reach(true, hand, openTo, palm, shape, show, 0.45f);
            else doctor.Reach(true, hand, show, openTo);

            if (At(touch - 0.5f)) breathRate = 0f;
            if (At(touch))
            {
                // It touches them, and there is nothing to be heard at all.
                Quiet();
                World(0f, 30f);
                Muffle(0.85f);
                Under(EndingAudio.Ring(), 0.12f);
                Beat(0.9f, 0.7f);
            }
            if (t < touch) { heartRate = 130f; return; }
            heartRate = 0f;
            fade = Smooth(touch, touch + 0.65f, t) * 0.75f;
            tunnel = 0.16f + 0.3f * Smooth(touch, touch + 1.05f, t);
            blur = 0.35f * Smooth(touch + 0.05f, touch + 1.15f, t);
        });

        // ---- down. It stands over them, and bends to see.
        var fallen = new Vector3(stood.x, floorY + 0.13f, stood.z) - facing * 0.25f;
        var onIt = glow.transform.position;
        yield return Shot(4.4f, (t, u) =>
        {
            float drop = Mathf.Clamp01(t / 0.95f);
            eye = Vector3.Lerp(stood, fallen, drop * drop);
            roll = 82f * Smooth(0.15f, 0.98f, t) - 5f * Mathf.Sin(Mathf.Clamp01((t - 0.98f) * 4f) * Mathf.PI);
            Look(t < 0.5f ? doctor.Head : Vector3.Lerp(doctor.At + Vector3.up * 0.3f, doctor.Head, 0.86f * Smooth(1.2f, 2.6f, t)), 0.6f);
            fade = 0.8f;
            blur = 0.24f + 0.26f * u;
            tunnel = 0.42f + 0.22f * u;
            unsteady = 0f;
            if (At(0.93f)) Sound(EndingAudio.Fall(), 0.8f);
            if (At(1.9f)) Beat(0.7f, 0.6f);
            Lit(1f);
            // From the floor there is only what the screen throws under the desk: it runs up the robe, and the mask comes into it.
            glow.transform.position = Vector3.Lerp(onIt, fallen - facing * 0.35f + Vector3.up * 0.55f, Smooth(0.4f, 1f, t));
            glow.intensity = DeskLight * Mathf.Lerp(1f, 2.5f, Smooth(0.4f, 1f, t));
            doctor.Stoop(16f - 8f * Smooth(0f, 0.9f, t) + 27f * Smooth(1.1f, 2.7f, t));
            doctor.Watch(eye, 1f, 0.5f, 14f);
            lids = 0.4f * Smooth(1.6f, 2.6f, t) + 0.6f * Smooth(3.2f, 4.0f, t);
        });
        candle.enabled = glow.enabled = edge.enabled = false;
        yield return Black(2.1f, t => { if (At(0.6f)) Sound(OfficeAudio.Latch(), 0.25f, 0.8f, 0.3f); if (At(1.3f)) Sound(OfficeAudio.Latch(), 0.2f, 0.95f, 0.2f); });

        // ---- the table. The eyes come open twice.
        if (legs != null) legs.LeaveChair(false, Vector3.zero, 0f);
        RoomLight = 0.1f;
        ScreenLight = 0.3f;
        var ground = Floor(office.Behind, 0.8f);
        var cut = -toDoor;
        doctor.Stand(ground, cut);
        doctor.Act("StandStiff", 0f, 0.6f, 0f);
        doctor.Eyes = true;
        doctor.EyeLight = 0.36f;
        // They are on their back. It leans in over their chest, and the lamp hangs behind its head.
        var table = ground + cut * 0.68f + Vector3.up * 0.93f;
        var lamp = Lamp("Surgery", ground + cut * 0.12f + Vector3.up * (ceilingY - floorY - 0.1f), new Color(1f, 0.93f, 0.78f), 4f, 9f, OnlyThem, ground + cut * 0.55f + Vector3.up, 80f, true);
        var spill = Lamp("Spill", lamp.transform.position, lamp.color, 4f, 1.6f, Room, ground + cut * 0.55f + Vector3.up, 80f);
        // What comes back up from the sheet.
        var kind = Lamp("Sheet", table + cut * 0.38f + Vector3.up * 0.3f, new Color(1f, 0.88f, 0.74f), 2.2f, 0.75f, OnlyThem);
        yield return Table(6.4f, doctor, table, cut, Voice("LineStill", Still), "Be still.   You are all right.", 1.3f, 0.20f, 0.36f, false);
        yield return Black(1.3f, t => { if (At(0.5f)) Sound(EndingAudio.Wet(1), 0.4f, 0.8f); });
        yield return Table(6.0f, doctor, table, cut, Voice("LineThereItIs", ThereItIs), "Ah.   There it is.", 2.3f, 0.10f, 0.26f, true);
        lamp.enabled = kind.enabled = spill.enabled = false;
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
        glow.enabled = true;
        glow.transform.position = Vector3.Lerp(seat, Monitor, 0.4f) + Vector3.up * 0.2f;
        glow.intensity = DeskLight;
        var moan = SoundBank.Take("CuredMoan", 1) ?? EndingAudio.Breath(false, 2);
        var cured = Voice("LineCured", Cured, 0.15f);
        yield return Shot(9.8f, (t, u) =>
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
            Bow(doctor, t - 7.0f, 24f);
            doctor.Watch(eye, 1f, 0.6f, 10f);
            if (At(5.4f)) Say(cured, "You are cured.", 0.85f, doctor.Head);
            if (At(7.5f)) Sound(SoundBank.Take("CuredMoan", 3) ?? moan, 0.6f, 0.86f);
            level = 1f - Smooth(9.2f, 9.7f, t);
        });
        if (hands != null) hands.Shown = false;
        Veins = Shaking = 0f;
    }

    /// <summary>How strongly the desk's light falls on it.</summary>
    const float DeskLight = 0.8f;
    const float EdgeLight = 1.6f;

    /// <summary>It stands and breathes, and from t = 0 on it bows, a hand on its heart: down in a second, held, and up again.</summary>
    static void Bow(EndingActor doctor, float t, float degrees)
    {
        float down = Smooth(0.35f, 1.5f, t) * (1f - Smooth(1.95f, 3.2f, t)), hand = Goes(0f, 1.05f, t) * (1f - Goes(2.2f, 3.4f, t));
        doctor.Live(1f - down);
        doctor.Stoop(degrees * down);
        if (doctor.Arms == null || hand <= 0f || doctor.Rig == null) return;
        // Flat on the left of its own chest, the elbow out.
        var side = Vector3.Cross(Vector3.up, doctor.Forward);
        var chest = doctor.Chest;
        var (up, ahead) = (chest.up, chest.ahead);
        doctor.Arms.Reach(true, chest.at + ahead * 0.17f - side * 0.035f + up * 0.02f, (-side * 0.86f + up * 0.45f + ahead * 0.12f).normalized, (-ahead - side * 0.1f).normalized,
            HandPose.Flat, hand, 0.75f);
    }

    /// <summary>The way a hand goes from one place to another (0 to 1): off quickly and to rest slowly, fastest a little before the middle (Flash and Hogan's smoothest way, leaning forward as a reach does).</summary>
    static float Goes(float from, float to, float t)
    {
        float u = 1f - Mathf.Pow(1f - Mathf.Clamp01((t - from) / (to - from)), 1.25f);
        return u * u * u * (u * (6f * u - 15f) + 10f);
    }

    /// <summary>Laid on them without a thought.</summary>
    static readonly HandPose Rests = new HandPose(new float4(16, 22, 13, -9), new float4(18, 26, 15, 0), new float4(21, 30, 18, 16), new float4(22, 32, 19, 26), new float4(-12, 34, 40, 14), 10, 0.7f);

    /// <summary>
    /// A moment on the table: the lids come half up, it is at work over them, and they go down again. found: it has what it
    /// was looking for, and holds it up into the light between finger and thumb. There is nothing there: nobody but SCP-049
    /// has ever seen the Pestilence.
    /// </summary>
    IEnumerator Table(float seconds, EndingActor doctor, Vector3 table, Vector3 cut, AudioClip line, string words, float at, float shut, float soft, bool found)
    {
        eye = table;
        var side = Vector3.Cross(cut, Vector3.up);              // to its left
        LookNow(table - cut * 0.34f + Vector3.up * 0.68f);
        yield return Shot(seconds, (t, u) =>
        {
            unsteady = 0.25f;
            // Its back is bent over them, and gives a little with what its hands do.
            float work = found ? 1f - Smooth(1.0f, 2.0f, t) : 1f, pull = Mathf.Max(0f, Mathf.Sin(t * 2.7f));
            doctor.Stoop(29f + 1.6f * pull * work + (found ? -5f * (1f - work) : 0f), found ? 5f : -5f);
            var face = doctor.Head;
            Look(Vector3.Lerp(face, table - cut * 0.4f + Vector3.up * 0.3f, 0.3f), 1.5f);
            roll = -24f;
            // The first time it is its hand that shuts them.
            float open = Smooth(0f, 1.3f, t) * (1f - (found ? Smooth(seconds - 1.2f, seconds - 0.1f, t) : Smooth(4.7f, 5.5f, t)));
            lids = 1f - open * (0.80f - shut + 0.07f * Mathf.Sin(t * 5.3f) * Mathf.Sin(t * 1.9f));
            blur = soft * (1f - 0.35f * Smooth(1f, 2.6f, t)) + 0.35f * (1f - open);
            twice = 0.5f * soft + 0.25f * (1f - open);
            fade = 0.42f;
            tunnel = 0.22f;

            var chest = table - cut * 0.33f + Vector3.up * 0.13f;
            // Up in their picture is over their head.
            var sight = (face - eye).normalized;
            var above = Vector3.ProjectOnPlane(cut, sight).normalized;
            // The right works: a stitch goes in, and the thread is drawn up and out to its side; it waits while it speaks.
            float busy = found ? work : 1f - Goes(1.1f, 1.6f, t);
            float stitch = Mathf.Repeat(t + 0.45f, 2.3f), drawn = Goes(0.35f, 1.35f, stitch) * (1f - Goes(1.55f, 2.25f, stitch)) * busy;
            var right = chest - side * (0.06f + 0.10f * drawn) + Vector3.up * (0.02f + 0.17f * drawn) - cut * 0.02f * drawn;
            var rightAlong = Vector3.Slerp((cut * 0.55f - Vector3.up * 0.8f + side * 0.25f).normalized, (cut * 0.75f + Vector3.up * 0.05f + side * 0.6f).normalized, drawn);
            var rightFaces = Vector3.Slerp((side * 0.8f - Vector3.up * 0.3f - cut * 0.4f).normalized, (side * 0.45f - Vector3.up * 0.85f - cut * 0.2f).normalized, drawn);
            // The left holds them down. When it speaks to them it comes up from there and is laid on their forehead, as one does
            // with a child in a fever, strokes it once, and then slides down and shuts their eyes, as one does for the dead.
            // It goes there with its palm down and its fingers across all the way: a hand that is held up open waves.
            float comes = found ? 0f : Goes(0.7f, 2.6f, t), over = found ? 0f : Goes(3.9f, 5.5f, t);
            var press = chest + side * 0.05f + Vector3.up * (0.005f + 0.008f * pull * busy) - cut * 0.05f;
            float strokes = Smooth(2.5f, 3.2f, t) - Smooth(3.2f, 3.9f, t);
            var brow = eye + sight * 0.145f + side * (0.05f + 0.022f * strokes) + above * (0.085f + 0.012f * strokes);
            var shuts = eye + sight * 0.10f + side * 0.03f - above * 0.02f;
            // Out to its side and round, not through the mask's place in the light.
            var round = (eye + sight * 0.28f + side * 0.14f - above * 0.02f) * 2f - (press + brow) * 0.5f;
            var left = Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(press, round, comes), Vector3.Lerp(round, brow, comes), comes), shuts, over);
            var leftAlong = Vector3.Slerp(Vector3.Slerp((cut * 0.35f - Vector3.up * 0.25f - side * 0.85f).normalized, (above * 0.30f - side * 0.94f - sight * 0.10f).normalized, comes), (above * 0.22f - side * 0.97f).normalized, over);
            var leftFaces = Vector3.Slerp(Vector3.Slerp((Vector3.down + cut * -0.1f).normalized, (-sight * 0.98f - above * 0.12f).normalized, comes), (-sight - above * 0.08f).normalized, over);
            var leftShape = HandPose.Lerp(Rests, HandPose.Flat, comes);
            if (found)
            {
                // It has something: up into the light before its mask, turned this way and that between finger and thumb. The
                // two point at the mask, so that they are seen from their side and it can be told what they do.
                float up = Goes(1.0f, 2.35f, t), turns = Mathf.Sin((t - 2.3f) * 1.55f) * Smooth(2.3f, 3.1f, t);
                var held = eye + sight * 0.44f - side * 0.148f + above * (0.05f + 0.004f * Mathf.Sin(t * 2.3f));
                right = Vector3.Lerp(right, held, up);
                var points = (above * 0.60f + side * 0.70f + sight * 0.25f).normalized;
                rightAlong = Vector3.Slerp(rightAlong, points, up);
                rightFaces = Vector3.Slerp(rightFaces, Quaternion.AngleAxis(16f * turns, points) * (side - above - sight).normalized, up);
            }
            if (doctor.Arms != null)
            {
                doctor.Arms.Reach(false, left, leftAlong, leftFaces, leftShape, 1f, 0.6f);
                doctor.Arms.Reach(true, right, rightAlong, rightFaces, HandPose.Holds, 1f, 0.55f);
            }
            // It looks at what it is doing, and at them when it speaks to them.
            var watched = found ? Vector3.Lerp(chest, doctor.Arms != null ? doctor.Arms.At(true) + Vector3.up * 0.06f : chest, 1f - work) : t > 1.0f && t < 4.4f ? eye : chest;
            doctor.Watch(watched, found ? 0.75f : 0.9f, 0.7f, found ? 5f + 15f * Smooth(1.8f, 3.2f, t) : 14f);
            if (At(at)) Say(line, words, 0.8f, doctor.Head);
            if (At(0.4f)) Sound(EndingAudio.Wet(0), 0.32f, 0.9f, 0.15f);
            if (At(found ? 1.2f : seconds * 0.8f)) Sound(EndingAudio.Wet(2), 0.38f, 0.85f, 0.2f);
            if (At(found ? 0.8f : 4.9f)) Sound(EndingAudio.Crack(1), 0.2f, 0.8f, 0.2f);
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
