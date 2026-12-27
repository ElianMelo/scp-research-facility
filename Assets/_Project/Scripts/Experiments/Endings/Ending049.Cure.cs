using System.Collections;
using UnityEngine;
using float4 = Unity.Mathematics.float4;

/// <summary>
/// SCP-049 out of the thermal chamber: the cure, all of it. It comes to the desk as a doctor, finds something wrong with the
/// operator (they shiver, or have a fever, or have the Pestilence and nothing else), and does what it takes for a cure. The eyes
/// come open twice on its table, and then again in the chair; and then they get up, which isn't their doing, and go with the
/// others, through the door that it holds for them and down the hall.
///   Called    a house call: a knock, a bow, good evening.
///   Patience  no knock, no bow. It bears them no ill will, but it is its turn now.
///   Examined  it has been standing over them all the time. The monitor goes out, and it is in the glass behind them; they never
///             leave the chair, and afterwards it shows them the result in the same glass.
///   Rounds    it comes with its other patients, and has to ask one of them to let it by.
/// </summary>
public sealed partial class Ending049
{
    /// <summary>They are in the chair for all of it.</summary>
    bool seated => manner == Manner.Examined;

    // It stands with its hands folded where it is at its ease, and stiffly where it isn't.
    string Waits => manner == Manner.Patience ? "StandStiff" : "StandFolded";

    IEnumerator Cure()
    {
        way = AnyWay();
        toDoor = Vector3.ProjectOnPlane(way.frame - seat, Vector3.up).normalized;
        bool cold = about == StolenVoices.Cold, hot = about == StolenVoices.Hot;
        Lamps(cold ? new Color(0.72f, 0.86f, 1f) : hot ? new Color(1f, 0.70f, 0.42f) : new Color(1f, 0.82f, 0.58f));

        yield return Comes();
        yield return cold ? Shivers() : hot ? Burns() : Sickens();
        if (manner == Manner.Patience) yield return Assures();
        yield return cold ? Pulse() : hot ? Cheek() : Throat();
        yield return Falls();
        candle.enabled = glow.enabled = edge.enabled = false;
        if (sheen != null) sheen.enabled = false;
        level = 1f;
        yield return Black(2.1f, t => { if (At(0.6f)) Sound(OfficeAudio.Latch(), 0.25f, 0.8f, 0.3f); if (At(1.3f)) Sound(OfficeAudio.Latch(), 0.2f, 0.95f, 0.2f); });

        // ---- the table. The eyes come open twice.
        if (legs != null) legs.LeaveChair(false, Vector3.zero, 0f);
        foreach (var d in dead) if (d != null) d.body.Visible = false;
        RoomLight = 0.1f;
        ScreenLight = 0.3f;
        ScreenOut = manner == Manner.Examined;
        var ground = Floor(office.Behind, 0.8f);
        var cut = -toDoor;
        // The table wants a place of its own, and what makes way for it doesn't stand on the way to the door.
        MakeWay(p => Mathf.Min(Off(p, ground - cut * 0.2f, ground + cut * 0.95f) - 0.15f, Mathf.Min(Off(p, seat, seat) - 0.35f, Off(p, way.In(-0.4f), seat))));
        doctor.Stand(ground, cut);
        doctor.Act("StandStiff", 0f, 0.6f, 0f);
        doctor.Eyes = true;
        doctor.EyeLight = 0.36f;
        // They are on their back. It leans in over their chest, and the lamp hangs behind its head.
        var table = ground + cut * 0.68f + Vector3.up * 0.93f;
        var white = cold ? new Color(0.86f, 0.94f, 1f) : hot ? new Color(1f, 0.84f, 0.62f) : new Color(1f, 0.93f, 0.78f);
        var lamp = Lamp("Surgery", ground + cut * 0.12f + Vector3.up * (ceilingY - floorY - 0.1f), white, 4f, 9f, OnlyThem, ground + cut * 0.55f + Vector3.up, 80f, true);
        var spill = Lamp("Spill", lamp.transform.position, lamp.color, 4f, 1.6f, Room, ground + cut * 0.55f + Vector3.up, 80f);
        // What comes back up from the sheet.
        var kind = Lamp("Sheet", table + cut * 0.38f + Vector3.up * 0.3f, new Color(1f, 0.88f, 0.74f), 2.2f, 0.75f, OnlyThem);
        yield return Cures(table, cut);
        lamp.enabled = kind.enabled = spill.enabled = false;
        yield return Black(3.0f, t =>
        {
            if (At(0f)) Under(null, 0f);
            if (At(1.9f)) Beat(1f, 0.5f);
        });
        if (seated) yield return Reflected();
        else yield return Leaves();
    }

    // ---------------------------------------------------------------- how it comes

    IEnumerator Comes() => manner switch
    {
        Manner.Patience => Strides(),
        Manner.Examined => Stands(),
        Manner.Rounds => Rounds(),
        _ => Calls(),
    };

    /// <summary>Where the operator ends up, and where it comes to stand before them.</summary>
    void Places(Vector3 feet, float height, Vector3 towards)
    {
        stood = new Vector3(feet.x, floorY + height, feet.z);
        facing = Vector3.ProjectOnPlane(towards - stood, Vector3.up).normalized;
        close = Floor(feet + facing * 0.92f, 0.35f);
        close = feet + Vector3.ProjectOnPlane(close - feet, Vector3.up).normalized * 0.92f;
        glow.transform.position = Vector3.Lerp(stood, new Vector3(Monitor.x, stood.y, Monitor.z), 0.27f) + Vector3.up * 0.06f;
    }

    /// <summary>Up out of the chair, and back from the door.</summary>
    void GetsUp()
    {
        Places(Floor(seat - toDoor * 0.95f - ahead * 0.75f, 0.9f), 1.62f, way.frame);
        if (legs != null) legs.LeaveChair(true, Vector3.ProjectOnPlane(seat + ahead * 0.05f, Vector3.up), 35f);
    }

    void Rises(float t)
    {
        Move(stood, 2.3f);
        if (At(0.05f)) Sound(OfficeAudio.Scrape(1), 0.3f, 1.25f);
        foreach (float at in new[] { 0.7f, 1.25f, 1.85f }) if (At(at)) Sound(OfficeAudio.Step(0, Mathf.RoundToInt(at * 7f)), 0.28f, 1.05f);
    }

    IEnumerator Calls()
    {
        var evening = new Line(Voice("LineEvening", Evening, 0.35f), "Good evening, doctor.");
        var unwell = new Line(Voice("LineUnwell", Unwell), "You don't look so very well.");
        yield return Black(1.4f);

        // ---- it has stopped. All of it.
        Sit();
        MakeWay(way.In(-0.4f), seat);
        doctor.Stand(way.In(-0.12f), way.inward);
        doctor.Act("StandFolded", 0.2f, 0.8f, 0f);
        doctor.Eyes = true;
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
            if (At(1.7f)) Says(evening, null, 0.75f);
            // Down with the bow, and then up, on to them.
            doctor.Watch(t < 2.2f ? doctor.At + doctor.Forward * 1.6f + Vector3.up * 0.4f : eye, t < 0.5f ? 0f : 0.9f, 0.8f, t < 2.2f ? 0f : 6f);
            if (At(3.4f)) breathRate = 26f;
        });

        // ---- up, and back from it. It comes on as one comes up to a bed.
        GetsUp();
        yield return Nearer(7.0f, 0.7f, unwell, 2.3f);
    }

    /// <summary>It comes on, and the operator goes back from it.</summary>
    IEnumerator Nearer(float seconds, float sets, Line? line, float at, float speed = 0.56f)
    {
        yield return Shot(seconds, (t, u) =>
        {
            Rises(t);
            Look(doctor.Head, 0.7f);
            Zoom(BaseFov - 2f, 1.5f);
            unsteady = 1.5f;
            Lit(Smooth(0.8f, 4f, t));
            if (t > sets && !doctor.Walk(close, "Stroll", speed, 150f, true)) Tread(doctor);
            else if (t > sets + 0.8f) { doctor.Act(Waits, 0f, 0.8f, 0.7f); doctor.Turn(eye, 70f); doctor.Live(0.8f); }
            doctor.Watch(eye, 0.95f, 0.5f, 8f * Smooth(2f, 4f, t));
            if (line is Line said && At(at)) Says(said, null, 0.8f);
            if (At(3.4f)) { heartRate = 96f; heartVolume = 0.35f; }
            heartRate = t > 3.4f ? 96f + 20f * u : 0f;
            Mourners();
        });
    }

    /// <summary>The chamber on the monitor is empty. It is heard all the way up the hall, not fast, and it doesn't stop at the door.</summary>
    IEnumerator Strides()
    {
        var turn = Spoken("MyTurn", "You've been master and jailer long enough.   It's my turn now.");
        yield return Black(1.4f);
        Sit();
        MakeWay(way.In(-0.4f), seat);
        doctor.Stand(way.In(-1.1f), way.inward);
        doctor.Act("StandStiff", 0.2f, 0.8f, 0f);
        doctor.Eyes = true;
        doctor.Shown = false;
        candle.intensity = 0.8f;
        // Nothing over the picture: it has to be seen that there is nobody in it.
        experiment.Screen.Alert(null);
        yield return Shot(5.2f, (t, u) =>
        {
            level = Smooth(0f, 0.6f, t);
            RoomLight = 0.5f;
            ScreenLight = 1f;
            if (At(0f)) { World(0.4f, 0.8f); breathRate = 22f; breathVolume = 0.22f; }
            // There is nobody in the picture.
            if (t < 3.7f) { Look(Monitor + Vector3.up * 0.02f, 0.8f); Zoom(BaseFov - 12f, 3f); }
            else { Look(way.frame + Vector3.up * 1.5f, 0.8f); Zoom(BaseFov - 4f, 1.4f); }
            if (At(1.6f)) World(0.1f, 0.8f);
            for (int i = 0; i < 6; i++)
                if (At(1.9f + i * 0.62f)) Sound(way.hall - way.inward * (4.2f - i * 0.7f) + Vector3.up * 0.1f, OfficeAudio.Step(0, i), 0.34f + 0.09f * i, 0.8f, 12f);
        });
        candle.intensity = 1.5f;
        GetsUp();
        yield return Nearer(1.4f + turn.Length + 1.6f, 0f, turn, 1.5f, 0.78f);
    }

    /// <summary>It doesn't want it to be misunderstood: a hand on its heart, and it means it.</summary>
    IEnumerator Assures()
    {
        var will = Spoken("NoIllWill", "I assure you, I bear you no ill will.");
        yield return Shot(will.Length + 1.7f, (t, u) =>
        {
            // As much of it as shows the hand.
            Look(doctor.Head + Vector3.down * 0.24f, 0.8f);
            Zoom(BaseFov, 2.5f);
            Lit(1f);
            doctor.Act(Waits, 0f, 0.7f, 0.7f);
            float hand = Goes(0.1f, 1.2f, t) * (1f - Goes(will.Length + 0.7f, will.Length + 1.7f, t));
            doctor.Stoop(11f - 7f * Smooth(0f, 1.2f, t) + 6f * Smooth(1.2f, 2.2f, t) + 0.4f * Mathf.Sin(t * 1.4f));
            // Over the shawl, or nobody sees it.
            if (hand > 0f) Puts(true, eye + Ahead * 0.70f - Aside * 0.05f + Vector3.down * (0.20f + 0.10f * (1f - hand)), Ahead * 0.1f + Aside * 0.95f + Vector3.up * 0.3f, Ahead + Vector3.up * 0.1f, Rests, hand, 0.6f);
            doctor.Watch(eye, 1f, 0.7f, 15f * Smooth(0.6f, 2f, t));
            if (At(0.8f)) Says(will);
            heartRate = 128f;
            unsteady = 1.8f;
            tunnel = 0.16f;
            Mourners();
        });
    }

    /// <summary>It is there already. The picture sinks, and there is the room in the glass, and it at their shoulder.</summary>
    IEnumerator Stands()
    {
        var still = Spoken("Sit", "Sit still.");
        yield return Black(1.4f);
        Sit();
        var right = Vector3.Cross(Vector3.up, ahead);
        // On the side of the door.
        var beside = right * (Vector3.Dot(right, toDoor) >= 0f ? 1f : -1f);
        MakeWay(seat - ahead * 1.6f, seat);
        doctor.Stand(seat - ahead * 0.95f + beside * 0.52f + Vector3.up * (floorY - seat.y), ahead - beside * 0.12f);
        doctor.Act("StandFolded", 0.2f, 0.8f, 0f);
        doctor.Eyes = true;
        var behind = Lamp("Behind", seat + Vector3.up * 0.75f - beside * 1.5f + ahead * 0.25f, new Color(0.92f, 0.96f, 1f), 4.5f, 0f, OnlyThem, seat - ahead * 1.0f + beside * 0.4f, 95f);
        yield return Shot(8.8f, (t, u) =>
        {
            if (At(0f)) { Hands(false); World(0.4f, 0.8f); breathRate = 20f; breathVolume = 0.2f; }
            level = Smooth(0f, 0.6f, t);
            RoomLight = Mathf.Lerp(0.55f, 0.16f, Smooth(1.6f, 2.6f, t));
            ScreenLight = Mathf.Lerp(0.8f, 0.03f, Smooth(1.6f, 2.2f, t));
            Reflect = 1f;
            if (At(1.7f)) { ScreenOut = true; Sound(Monitor, EndingAudio.PowerDown(), 0.22f, 1.3f); World(0.05f, 1f); }
            behind.intensity = 6.5f * Smooth(1.9f, 3.4f, t);
            Look(Monitor + Vector3.up * 0.02f, 1f);
            Zoom(BaseFov - 14f * Smooth(1.8f, 7f, t), 2f);
            unsteady = 1.1f;
            heartRate = t > 3.2f ? 92f + 24f * u : 0f;
            heartVolume = 0.4f;
            // It bends to their ear.
            float bends = Smooth(4.0f, 6.0f, t);
            doctor.Live(1f - bends);
            doctor.Stoop(20f * bends, -4f * bends);
            doctor.Watch(Vector3.Lerp(Monitor, eye, Smooth(3.6f, 5f, t)), 0.9f, 0.9f, 10f * bends);
            if (At(5.7f)) Says(still, eye - ahead * 0.22f + beside * 0.24f, 0.9f);
            if (At(5.5f)) breathRate = 0f;
        });

        // ---- the chair is turned round for them.
        behind.enabled = false;
        Hands(true);
        Reflect = 0f;
        Places(new Vector3(seat.x, floorY, seat.z), seat.y - floorY, seat - ahead + beside * 0.35f);
        doctor.Stand(close, seat - close);
        doctor.Act("StandFolded", 0.3f, 0.8f, 0f);
        doctor.Eyes = true;
        yield return Shot(4.2f, (t, u) =>
        {
            RoomLight = 0.16f + 0.4f * Smooth(0.6f, 2.2f, t);
            if (At(0.15f)) Sound(OfficeAudio.Scrape(2), 0.2f, 1.2f);
            float turned = Vector3.SignedAngle(ahead, facing, Vector3.up);
            var round = eye + Quaternion.AngleAxis(turned * Smooth(0.2f, 2.6f, t), Vector3.up) * ahead;
            Look(Vector3.Lerp(round, doctor.Head, Smooth(1.6f, 2.8f, t)), 0.35f);
            Zoom(BaseFov, 2f);
            Lit(Smooth(0.4f, 1.8f, t));
            unsteady = 1.4f;
            heartRate = 112f + 8f * u;
            doctor.Live();
            doctor.Stoop(9f * Smooth(1.6f, 3.6f, t));
            doctor.Watch(eye, 1f, 0.6f, 8f);
            if (At(2.4f)) { breathRate = 26f; breathVolume = 0.24f; }
        });
    }

    /// <summary>A dead man stands in the door, and doesn't do anything. It comes up behind him, and he makes room for it.</summary>
    IEnumerator Rounds()
    {
        var man = Spoken("Know", "You know this man, then?");
        yield return Black(1.4f);
        Sit();
        MakeWay(way.In(-0.4f), seat);
        // Where he will stand once he has made room, and which side of the door that is.
        var (place, across) = Beside(0.62f, 0.92f);
        var first = Patient(0, way.In(0.16f), way.inward);
        // The next one waits outside, wherever nothing stands in that hall.
        Vector3 Waiting()
        {
            foreach (float back in new[] { 1.5f, 1.3f, 1.7f, 1.1f })
                foreach (float beside in new[] { -0.25f, 0f, -0.45f, 0.25f })
                {
                    var at = way.In(-back) + across * beside;
                    if (!Physics.CheckCapsule(at + Vector3.up * 0.4f, at + Vector3.up * 1.6f, 0.24f, ~0, QueryTriggerInteraction.Ignore)) return at;
                }
            return way.In(-1.5f) - across * 0.25f;
        }
        var second = Patient(1, Waiting(), way.inward);
        if (second != null) second.body.Visible = false;
        doctor.Stand(way.In(-1.25f), way.inward);
        doctor.Act("StandFolded", 0.2f, 0.8f, 0f);
        doctor.Eyes = true;
        doctor.Shown = false;
        yield return Shot(4.4f, (t, u) =>
        {
            level = Smooth(0f, 0.6f, t);
            RoomLight = 0.55f;
            ScreenLight = 0.8f;
            if (At(0f)) { World(0.4f, 0.8f); breathRate = 22f; breathVolume = 0.2f; }
            if (t < 1.7f) Look(Monitor, 0.8f);
            else Look(way.frame + Vector3.up * 1.45f, 0.9f);
            if (At(1.0f)) { Sound(way.frame + Vector3.up * 1.5f, Moan(0), 0.5f, 0.9f); World(0.1f, 1f); }
            if (first != null) first.body.Look(eye, Smooth(2.8f, 3.6f, t) * 0.8f);
            Zoom(BaseFov - 10f * Smooth(2.2f, 4f, t), 1.6f);
        });

        // ---- a hand on his shoulder, from behind.
        float speaks = 3.0f, moves = speaks + man.Length + 0.2f, whole = moves + 2.2f;
        doctor.Act("StandFolded", 0.2f, 0.8f, 0f);
        doctor.Eyes = true;
        yield return Shot(whole, (t, u) =>
        {
            Look(Vector3.Lerp(way.frame + Vector3.up * 1.5f, doctor.Head, 0.5f), 0.9f);
            Zoom(BaseFov - 15f, 2.4f);
            Lit(0.5f);
            unsteady = 1.2f;
            var behind = way.In(-0.42f) - across * 0.24f;
            if (!doctor.Walk(behind, "Stroll", 0.5f, 150f, true)) Tread(doctor);
            else { doctor.Act("StandFolded", 0f, 0.8f, 0.7f); doctor.Turn(eye, 70f); doctor.Live(0.8f); }
            // On the shoulder that its face is over, as they see it.
            var man_ = first != null ? first.at : way.In(0.16f);
            var beyond = Vector3.Cross(Vector3.up, man_ - eye);
            float near_ = Mathf.Sign(Vector3.Dot(across, beyond) * Vector3.Dot(behind - man_, beyond));
            var shoulder = man_ + Vector3.up * 1.50f + across * near_ * 0.15f - way.inward * 0.01f;
            float laid = first == null ? 0f : Goes(1.7f, 2.8f, t) * (1f - Goes(moves + 0.1f, moves + 0.9f, t));
            Puts(Vector3.Dot(across, Vector3.Cross(Vector3.up, doctor.Forward)) > 0f, shoulder, (way.inward * 0.8f + Vector3.down * 0.35f + across * 0.3f), Vector3.down * 0.9f + way.inward * -0.2f, Rests, laid, 0.6f);
            doctor.Watch(t > 1.4f && t < speaks + man.Length * 0.45f ? shoulder + Vector3.up * 0.15f : eye, 0.95f, 0.8f, 9f);
            if (At(speaks)) Says(man, null, 0.8f);
            if (At(speaks + 0.4f)) { heartRate = 92f; heartVolume = 0.3f; }
            if (t > moves) Drags(first, place, 0.5f);
            if (At(moves + 0.4f)) Sound(place + Vector3.up * 1.5f, Moan(1), 0.4f, 0.86f);
            Mourners();
        });
        if (second != null) { second.body.Visible = true; second.body.Stand(); }
        GetsUp();
        yield return Shot(6.4f, (t, u) =>
        {
            Rises(t);
            Look(doctor.Head, 0.7f);
            Zoom(BaseFov - 2f, 1.5f);
            unsteady = 1.5f;
            Lit(Smooth(0.8f, 4f, t));
            if (!doctor.Walk(close, "Stroll", 0.6f, 150f, true)) Tread(doctor);
            else { doctor.Act(Waits, 0f, 0.8f, 0.7f); doctor.Turn(eye, 70f); doctor.Live(0.8f); }
            doctor.Watch(eye, 0.95f, 0.5f, 8f * Smooth(2f, 4f, t));
            // The next one is in the door.
            Drags(first, place, 0.5f);
            if (t > 1.2f) Drags(second, way.In(-0.05f), 0.42f);
            heartRate = 100f + 16f * u;
            heartVolume = 0.36f;
            Mourners();
        });
    }

    // ---------------------------------------------------------------- it looks them over

    /// <summary>How low their eyes are: 0 standing, 1 in the chair. It bends further down to them.</summary>
    float Low => Mathf.InverseLerp(1.6f, 1.2f, stood.y - floorY);

    /// <summary>
    /// It bends to them: down to the chest, up to the throat, and then it holds quite still. watches: what it looks at, by the
    /// second. The rest goes with the experiment.
    /// </summary>
    IEnumerator Over(float seconds, System.Func<float, Vector3> watches, System.Action<float, float> also)
    {
        yield return Shot(seconds, (t, u) =>
        {
            Look(doctor.Head + Vector3.down * 0.04f, 0.6f);
            Zoom(BaseFov - 12f, 4f);
            Lit(1f);
            if (!doctor.Walk(close, "Stroll", 0.5f, 150f, true)) Tread(doctor);
            else { doctor.Act(Waits, 0f, 0.7f, 0.7f); doctor.Turn(eye, 70f); }
            float over = 16f * Low + 5f * Smooth(0.5f, 2.0f, t) + 6f * Smooth(2.6f, 4.0f, t);
            doctor.Stoop(over + 0.5f * Mathf.Sin(t * 1.4f), 3f * Smooth(1f, 2.4f, t) - 5f * Smooth(2.8f, 4.2f, t));
            doctor.Watch(watches(t), 1f, 0.8f, 8f + 13f * Smooth(1.2f, 3f, t));
            heartRate = 116f + 14f * u;
            heartVolume = 0.35f + 0.25f * u;
            tunnel = 0.16f * u;
            unsteady = 1.5f + 0.5f * u;
            also(t, u);
            Mourners();
        });
    }

    /// <summary>The way it looks somebody over: the chest, the throat, the eyes.</summary>
    Vector3 Downwards(float t) => t < 1.7f ? eye + Vector3.down * 0.55f : t < 3.1f ? eye + Vector3.down * 0.18f : eye;

    IEnumerator Sickens()
    {
        var smell = new Line(Voice("LineSmell", Smell), "Hush.   I can see it in your eyes.");
        var pestilence = new Line(Voice("LinePestilence", Pestilence), "Pestilence.");
        yield return Over(7.4f, Downwards, (t, u) =>
        {
            if (t > 3.4f && t < 4.9f) doctor.Rig?.Breathe(4f * Mathf.Sin((t - 3.4f) / 1.5f * Mathf.PI));
            if (At(0.9f)) Says(smell);
            if (At(5.0f)) Says(pestilence, null, 0.8f);
        });
    }

    IEnumerator Shivers()
    {
        var shudder = Spoken("Shudder", "You are cold.   You shudder.");
        float puffs = 0f;
        yield return Over(shudder.Length + 4.0f, t => t < 1.2f ? eye : t < 3.4f ? eye + Vector3.down * 0.42f : eye, (t, u) =>
        {
            // They can't keep still, and their breath stands in the air. Its own doesn't.
            float cold = Smooth(0f, 2f, t);
            unsteady = 1.6f + 1.3f * cold;
            roll = 0.5f * cold * Mathf.Sin(t * 47f) * (0.5f + 0.5f * Mathf.Sin(t * 2.3f));
            fade = 0.16f * cold;
            if (t > puffs) { puffs = t + 1.5f; Fogs(eye + Ahead * 0.20f + Vector3.down * 0.13f, Ahead * 0.16f + Vector3.up * 0.05f, 0.13f); }
            if (At(1.0f)) Says(shudder);
        });
    }

    IEnumerator Burns()
    {
        var ill = Spoken("LookIll", "You look ill.");
        var fever = Spoken("Fever", "Fever.");
        yield return Over(7.2f, Downwards, (t, u) =>
        {
            Swims(Smooth(0f, 3f, t));
            heartRate = 128f + 14f * u;
            if (At(0.9f)) Says(ill);
            if (t > 3.2f && t < 4.6f) doctor.Rig?.Breathe(4f * Mathf.Sin((t - 3.2f) / 1.4f * Mathf.PI));
            if (At(4.9f)) Says(fever, null, 0.8f);
        });
    }

    /// <summary>Everything swims, as it does in a fever.</summary>
    void Swims(float much)
    {
        float t = Time.time;
        blur = much * (0.07f + 0.05f * Mathf.Sin(t * 1.3f));
        twice = much * (0.09f + 0.06f * Mathf.Sin(t * 0.9f + 1f));
        level = 1f + 0.10f * much * Mathf.Sin(t * 1.7f);
        roll = 2.2f * much * Mathf.Sin(t * 0.8f);
    }

    // ---------------------------------------------------------------- how it does it

    Light sheen;

    /// <summary>It comes that little nearer, and bends to them.</summary>
    void Nears(float t, float from, float until, float further = 0f)
    {
        Zoom(BaseFov - 9f, 2.5f);
        Lit(1f);
        var here = new Vector3(stood.x, close.y, stood.z);
        doctor.Stand(Vector3.Lerp(close, here + (close - here).normalized * 0.8f, Smooth(from, until, t)), eye - doctor.At);
        doctor.Stoop(11f + 15f * Low + further + 0.4f * Mathf.Sin(t * 1.4f), -2f);
        // What their own shirt throws back on a hand that is this near, or it is only a black shape.
        if (sheen == null) sheen = Lamp("Sheen", eye, new Color(0.80f, 0.90f, 0.82f), 0.75f, 0f, OnlyThem);
        sheen.transform.position = eye + Vector3.down * 0.14f - Ahead * 0.02f + Aside * 0.10f;
        sheen.intensity = 0.045f * Smooth(from, until, t);
        Mourners();
    }

    /// <summary>
    /// The neck. The hand is shown to them first, open and empty, as one would to a frightened animal; then it goes to the side
    /// of their neck, two fingers out, as a doctor feels for a pulse.
    /// </summary>
    IEnumerator Throat()
    {
        var afraid = new Line(Voice("LineAfraid", Afraid, 0.12f), "Do not be afraid.");
        const float touch = 4.05f;
        yield return Shot(5.4f, (t, u) =>
        {
            Vector3 to = Ahead, aside = Aside;
            float show = Goes(0.45f, 1.9f, t), go = Goes(2.45f, touch, t);
            Nears(t, 2.2f, 3.9f, 5f * go);
            // Their eyes go with it, and come back to the mask.
            Look(Vector3.Lerp(doctor.Head + Vector3.down * 0.03f, doctor.Arms != null ? doctor.Arms.At(true) : doctor.Hand(true), 0.42f * Smooth(0.7f, 1.8f, t) * (1f - Smooth(2.7f, 3.7f, t))), 0.7f);
            doctor.Watch(eye, 1f, 0.6f, 21f - 6f * go);
            // A palm that lies open is lit from above.
            sheen.transform.position = eye + Vector3.up * 0.10f + Ahead * 0.10f;
            sheen.intensity = 0.13f * Smooth(0.6f, 1.8f, t) * (1f - 0.6f * go);
            if (At(0.55f)) Says(afraid);

            var held = eye + to * 0.42f - aside * 0.12f + Vector3.down * (0.175f - 0.012f * Mathf.Sin(t * 1.9f));
            var turn = eye + to * 0.27f - aside * 0.17f + Vector3.down * 0.18f;
            var neck = eye + to * 0.075f - aside * 0.075f + Vector3.down * 0.175f;
            var openTo = Vector3.Slerp((-to * 0.58f + aside * 0.79f + Vector3.up * 0.10f).normalized, (-to * 0.93f + Vector3.up * 0.33f + aside * 0.12f).normalized, go);
            var palm = Vector3.Slerp((-to * 0.36f - aside * 0.10f + Vector3.up * 0.92f).normalized, (aside + Vector3.up * 0.18f).normalized, Smooth(2.4f, 3.7f, t));
            // It opens on its way, and is open before it is there; and it is two fingers before it touches them.
            var shape = HandPose.Lerp(HandPose.Lerp(HandPose.Loose, HandPose.Open, Goes(0.75f, 1.75f, t)), HandPose.Feels, Goes(2.6f, 3.7f, t));
            Puts(true, Curve(held, turn, neck, go, t), openTo, palm, shape, show);
            if (At(touch - 0.5f)) breathRate = 0f;
            heartRate = 130f;
            Dies(t, touch);
        });
    }

    /// <summary>
    /// The pulse. They hold out a hand, because they were asked to, and it lays two fingers on the wrist and counts. There is
    /// less and less to count, and what spreads from under its fingers is black.
    /// </summary>
    IEnumerator Pulse()
    {
        var give = Spoken("Hand", "Give me your hand.");
        const float touch = 3.3f, stops = 8.2f;
        float beats = 0f, puffs = 0f;
        var palm = Lamp("Palm", eye, new Color(0.88f, 0.94f, 1f), 0.8f, 0f, Everything);
        yield return Shot(9.6f, (t, u) =>
        {
            Vector3 to = Ahead, aside = Aside;
            Nears(t, 1.4f, 3.0f, 4f);
            // Out it goes: the operator's right, palm up, not steady.
            var wrist = eye + to * 0.37f + aside * 0.045f + Vector3.down * 0.235f + Vector3.up * 0.004f * Mathf.Sin(t * 31f) * (1f - Smooth(touch, stops, t));
            if (hands != null)
            {
                hands.Shown = t > 1.0f;
                hands.AtWrist = true;
                hands.Lies = Slack;
                hands.Given = (wrist, (to * 0.80f - aside * 0.58f + Vector3.up * 0.05f).normalized, (Vector3.down + aside * 0.10f).normalized);
            }
            // What light there is falls on it, or the black that spreads there isn't seen.
            palm.transform.position = wrist + Vector3.up * 0.30f - to * 0.10f + aside * 0.16f;
            palm.intensity = 0.10f * Smooth(1.2f, 2.4f, t) * (1f - Smooth(stops, stops + 0.8f, t));
            Look(Vector3.Lerp(doctor.Head + Vector3.down * 0.05f, wrist + to * 0.05f, Smooth(1.0f, 2.4f, t) * (0.62f - 0.42f * Smooth(6.2f, 7.6f, t))), 0.8f);
            doctor.Watch(t < 1.6f || t > 6.4f ? eye : wrist, 1f, 0.8f, t > 3.6f ? 16f : 8f);
            if (At(0.4f)) Says(give);

            float comes = Goes(1.7f, touch, t);
            // From where their thumb is, as it is done: its fingers across the inside of the wrist, its thumb under it.
            var thumbs = (to * 0.58f + aside * 0.80f).normalized;
            var over = wrist + (to * 0.80f - aside * 0.58f) * 0.022f + thumbs * 0.054f + Vector3.up * 0.078f;
            var hand = Curve(wrist + thumbs * 0.24f + to * 0.10f + Vector3.up * 0.02f, wrist + thumbs * 0.16f + Vector3.up * 0.13f, over, comes, t);
            Puts(false, hand, Vector3.Slerp((-to * 0.75f - aside * 0.4f + Vector3.up * 0.15f).normalized, (-thumbs * 0.99f - Vector3.up * 0.08f).normalized, comes), Vector3.Slerp((Vector3.down - aside * 0.35f).normalized, (Vector3.down + thumbs * 0.05f).normalized, comes),
                HandPose.Lerp(HandPose.Loose, Counts, Goes(2.0f, 3.1f, t)), Goes(1.5f, 2.6f, t), 0.8f);

            // Nothing else is heard but what it is listening for.
            if (At(touch)) { World(0f, 0.8f); breathRate = 0f; }
            unsteady = 2.4f * (1f - Smooth(touch, touch + 1.5f, t));
            fade = 0.16f + 0.3f * Smooth(touch, stops, t);
            Veins = Smooth(touch + 0.4f, stops, t);
            if (t < touch) { heartRate = 118f; if (t > puffs) { puffs = t + 1.3f; Fogs(eye + to * 0.20f + Vector3.down * 0.13f, to * 0.16f + Vector3.up * 0.05f, 0.13f); } }
            else
            {
                // Each beat later than the last.
                heartRate = 0f;
                if (t > beats && t < stops - 0.9f) { beats = t + Mathf.Lerp(0.58f, 1.75f, Mathf.InverseLerp(touch, stops - 0.9f, t)); Beat(0.75f - 0.35f * Mathf.InverseLerp(touch, stops, t), Mathf.Lerp(1f, 0.8f, Mathf.InverseLerp(touch, stops, t))); }
            }
            Dies(t, stops);
        });
        hands?.Release();
        palm.enabled = false;
        Veins = 0f;
    }

    /// <summary>The cheek. The backs of its fingers laid to it, as one feels for a fever in a child. They are cool; the fever goes, and everything else with it.</summary>
    IEnumerator Cheek()
    {
        var there = Spoken("There", "There, there.");
        const float touch = 2.6f, cools = 5.0f;
        yield return Shot(6.6f, (t, u) =>
        {
            Vector3 to = Ahead, aside = Aside;
            float go = Goes(0.5f, touch, t), down = Smooth(touch + 0.4f, cools, t);
            Nears(t, 0.8f, 2.6f, 5f);
            Swims(1f - Smooth(touch, cools, t));
            Look(Vector3.Lerp(doctor.Head + Vector3.down * 0.05f, doctor.Arms != null ? doctor.Arms.At(true) : doctor.Head, 0.34f * Smooth(0.8f, 1.8f, t) * (1f - 0.6f * Smooth(2.6f, 3.6f, t))), 0.7f);
            doctor.Watch(eye - aside * 0.06f, 1f, 0.7f, 17f);
            // The back of it to them all the way, across, from below: as one feels a forehead. It lies there, and then it goes a little to the side.
            var brow = eye + to * (0.105f - 0.010f * down) - aside * (0.020f + 0.030f * down) + Vector3.up * 0.094f;
            var hand = Curve(eye + to * 0.42f - aside * 0.17f + Vector3.down * 0.36f, eye + to * 0.33f - aside * 0.12f + Vector3.down * 0.02f, brow, go, t);
            Puts(true, hand, Vector3.Slerp((aside * 0.80f - to * 0.35f + Vector3.up * 0.40f).normalized, (aside * 0.94f + to * 0.05f + Vector3.up * 0.30f).normalized, go), Vector3.Slerp((to * 0.55f - aside * 0.1f + Vector3.down * 0.75f).normalized, (to * 0.98f + Vector3.up * 0.16f).normalized, go),
                HandPose.Lerp(HandPose.Loose, Cups, Goes(1.0f, 2.4f, t)), Goes(0.3f, 1.5f, t), 0.5f);
            if (At(touch + 0.35f)) Says(there);
            heartRate = Mathf.Lerp(140f, 60f, Smooth(touch, cools, t));
            if (At(touch)) breathRate = 14f;
            if (At(cools - 0.6f)) breathRate = 0f;
            Dies(t, cools + 0.2f);
        });
    }

    /// <summary>Down. It stands over them, and bends to see.</summary>
    IEnumerator Falls()
    {
        float down = seated ? 0.75f : 0.95f;
        var fallen = new Vector3(stood.x, floorY + 0.13f, stood.z) - facing * 0.25f;
        var from = eye;
        var onIt = glow.transform.position;
        yield return Shot(4.4f, (t, u) =>
        {
            float drop = Mathf.Clamp01(t / down);
            level = 1f;
            twice = 0f;
            eye = Vector3.Lerp(from, fallen, drop * drop);
            roll = 82f * Smooth(0.15f, 0.98f, t) - 5f * Mathf.Sin(Mathf.Clamp01((t - 0.98f) * 4f) * Mathf.PI);
            Look(t < 0.5f ? doctor.Head : Vector3.Lerp(doctor.At + Vector3.up * 0.3f, doctor.Head, 0.86f * Smooth(1.2f, 2.6f, t)), 0.6f);
            fade = 0.8f;
            blur = 0.24f + 0.26f * u;
            tunnel = 0.42f + 0.22f * u;
            unsteady = 0f;
            if (At(down - 0.02f)) Sound(EndingAudio.Fall(), 0.8f);
            if (At(1.9f)) Beat(0.7f, 0.6f);
            Lit(1f);
            // From the floor there is only what the screen throws under the desk: it runs up the robe, and the mask comes into it.
            glow.transform.position = Vector3.Lerp(onIt, fallen - facing * 0.35f + Vector3.up * 0.55f, Smooth(0.4f, 1f, t));
            glow.intensity = DeskLight * Mathf.Lerp(1f, 2.5f, Smooth(0.4f, 1f, t));
            doctor.Stoop(16f - 8f * Smooth(0f, 0.9f, t) + 27f * Smooth(1.1f, 2.7f, t));
            doctor.Watch(eye, 1f, 0.5f, 14f);
            lids = 0.4f * Smooth(1.6f, 2.6f, t) + 0.6f * Smooth(3.2f, 4.0f, t);
            Mourners();
        });
    }

    /// <summary>Half closed, as a hand is whose back is to be laid on something; the thumb lies beside the fingers, not in them (FingerFit.cs).</summary>
    static readonly HandPose Curled = new HandPose(new float4(52, 60, 38, -4), new float4(57, 69, 43, 0), new float4(60, 70, 44, 15), new float4(53, 67, 42, 24), new float4(-16, 23, 45, 16), 23, 0.4f);

    // ---------------------------------------------------------------- the table

    /// <summary>
    /// What it does while the eyes are open.
    ///   Strokes  it speaks to them, strokes their forehead and shuts their eyes.
    ///   Finds    it has what it was looking for, and holds it up into the light between finger and thumb. There is nothing
    ///            there: nobody but SCP-049 has ever seen the Pestilence.
    ///   Shows    the same with the lancet, before it begins.
    /// </summary>
    enum Does { Strokes, Finds, Shows }

    /// <summary>What one sees of the cure depends on what was wrong with them: two moments of it.</summary>
    IEnumerator Cures(Vector3 table, Vector3 cut)
    {
        var thereItIs = new Line(Voice("LineThereItIs", ThereItIs), "Ah.   There it is.");
        IEnumerator Dark(float seconds, bool drips = false)
        {
            float next = 0f;
            yield return Black(seconds, t => { if (At(0.5f)) Sound(EndingAudio.Wet(1), 0.4f, 0.8f); if (drips && t > next) { next = t + 0.62f; Sound(OfficeAudio.Drip(Mathf.RoundToInt(t * 9f)), 0.5f, 1.15f, -0.3f); } });
        }
        if (about == StolenVoices.Hot)
        {
            // It lets their blood: the lancet first, held up into the light. Then it is heard running into a bowl.
            yield return Table(5.6f, table, cut, Does.Shows, null, 0f, 0.14f, 0.24f);
            yield return Dark(1.9f, true);
            yield return Table(6.4f, table, cut, Does.Strokes, Spoken("ShutEyes", "Shut your eyes, and lie still."), 1.2f, 0.20f, 0.40f, true);
            yield break;
        }
        if (about == StolenVoices.Cold) yield return Table(7.0f, table, cut, Does.Strokes, Spoken("Comfort", "Don't talk now.   We're going to make you comfortable."), 0.9f, 0.20f, 0.36f);
        else yield return Table(6.4f, table, cut, Does.Strokes, new Line(Voice("LineStill", Still), "Be still.   You are all right."), 1.3f, 0.20f, 0.36f);
        yield return Dark(1.3f);
        yield return Table(6.0f, table, cut, Does.Finds, thereItIs, 2.3f, 0.10f, 0.16f);
    }

    /// <summary>A moment on the table: the lids come half up, it is at work over them, and they go down again.</summary>
    IEnumerator Table(float seconds, Vector3 table, Vector3 cut, Does does, Line? line, float at, float shut, float soft, bool drips = false)
    {
        bool found = does == Does.Finds || does == Does.Shows, shows = does == Does.Shows;
        // A lancet, or forceps with what it has found in them.
        Transform tool = null, shred = null;
        if (found && doctor.Bone("Index3.R") != null)
        {
            tool = new GameObject("Tool").transform;
            tool.SetParent(stage, false);
            if (shows) EndingProps.Lancet(tool);
            else shred = EndingProps.Forceps(tool);
        }
        float next = 0f;
        eye = table;
        var side = Vector3.Cross(cut, Vector3.up);              // to its left
        LookNow(table - cut * 0.34f + Vector3.up * 0.68f);
        yield return Shot(seconds, (t, u) =>
        {
            unsteady = 0.25f;
            // Its back is bent over them, and gives a little with what its hands do.
            float work = shows ? Smooth(3.6f, 4.4f, t) : found ? 1f - Smooth(1.0f, 2.0f, t) : 1f, pull = Mathf.Max(0f, Mathf.Sin(t * 2.7f));
            doctor.Stoop(29f + 1.6f * pull * work + (found ? -5f * (1f - work) : 0f), found ? 5f : -5f);
            var face = doctor.Head;
            Look(Vector3.Lerp(face, table - cut * 0.4f + Vector3.up * 0.3f, 0.3f), 1.5f);
            roll = -24f;
            // The first time it is its hand that shuts them.
            float open = Smooth(0f, 1.3f, t) * (1f - (found ? Smooth(seconds - 1.2f, seconds - 0.1f, t) : Smooth(4.9f, 5.5f, t)));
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
            // The left holds them down. When it speaks to them it comes up from there, low and to the side, and is laid to their
            // cheek, as one holds the face of somebody who is afraid; and then it goes over their eyes and shuts them, as one
            // does for the dead. It is never held up on the way: a hand that is held up waves, or is a claw.
            float comes = found ? 0f : Goes(1.0f, 2.8f, t), over = found ? 0f : Goes(4.0f, 5.4f, t);
            var press = chest + side * 0.05f + Vector3.up * (0.005f + 0.008f * pull * busy) - cut * 0.05f;
            float strokes = Smooth(2.8f, 3.4f, t) - Smooth(3.4f, 4.0f, t);
            var cheek = eye + sight * 0.048f + side * 0.104f + above * (-0.024f + 0.014f * strokes);
            var shuts = eye + sight * 0.082f + side * 0.022f + above * 0.004f;
            var round = eye + sight * 0.27f + side * 0.24f - above * 0.20f;
            var left = Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(press, round, comes), Vector3.Lerp(round, cheek, comes), comes), shuts, over);
            var leftAlong = Vector3.Slerp(Vector3.Slerp((cut * 0.35f - Vector3.up * 0.25f - side * 0.85f).normalized, (above * 0.95f - sight * 0.24f + side * 0.06f).normalized, comes), (above * 0.62f - side * 0.78f).normalized, over);
            var leftFaces = Vector3.Slerp(Vector3.Slerp((Vector3.down + cut * -0.1f).normalized, (-side * 0.90f - sight * 0.36f).normalized, comes), (-sight - above * 0.06f).normalized, over);
            var leftShape = HandPose.Lerp(Rests, Cups, comes);
            if (found)
            {
                // It has something: up into the light before its mask, turned this way and that between finger and thumb. They
                // are seen from the thumb's side, or it is a fist that is held up.
                float up = shows ? 1f - Goes(3.3f, 4.5f, t) : Goes(1.0f, 2.35f, t), turns = Mathf.Sin((t - (shows ? 0.6f : 2.3f)) * 1.55f) * (shows ? 1f : Smooth(2.3f, 3.1f, t));
                var held = eye + sight * 0.44f - side * 0.148f + above * (0.05f + 0.004f * Mathf.Sin(t * 2.3f));
                right = Vector3.Lerp(right, held, up);
                var points = (above * 0.72f + side * 0.60f + sight * 0.14f).normalized;
                var faces = (above * 0.66f - side * 0.74f - sight * 0.22f).normalized;
                held += above * 0.012f - side * 0.012f;
                rightAlong = Vector3.Slerp(rightAlong, points, up);
                rightFaces = Vector3.Slerp(rightFaces, Quaternion.AngleAxis(9f * turns, points) * faces, up);
                // It goes on from the two fingers, and catches the lamp as it is turned.
                if (tool != null) EndingProps.Hold(tool, doctor.Bone("Index3.R"), doctor.Bone("Thumb3.R"), Vector3.Slerp((cut * 0.2f - Vector3.up).normalized, shows ? (above * 0.74f + side * 0.64f - sight * 0.10f).normalized : (side * 0.84f + above * 0.50f - sight * 0.10f).normalized, up), (shows ? 70f : 34f) * turns, shred);
            }
            if (doctor.Arms != null)
            {
                doctor.Arms.Reach(false, left, leftAlong, leftFaces, leftShape, 1f, 0.6f);
                doctor.Arms.Reach(true, right, rightAlong, rightFaces, HandPose.Holds, 1f, 0.55f);
            }
            // It looks at what it is doing, and at them when it speaks to them.
            var watched = found ? Vector3.Lerp(chest, doctor.Arms != null ? doctor.Arms.At(true) + Vector3.up * 0.06f : chest, 1f - work) : t > 1.0f && t < 4.4f ? eye : chest;
            doctor.Watch(watched, found ? 0.75f : 0.9f, 0.7f, shows ? 14f : found ? 5f + 15f * Smooth(1.8f, 3.2f, t) : 14f);
            if (line is Line said && At(at)) Says(said, null, 0.8f);
            if (drips && t > next) { next = t + 0.66f; Sound(OfficeAudio.Drip(Mathf.RoundToInt(t * 9f)), 0.42f, 1.15f, -0.3f); }
            if (about == StolenVoices.Cold) Hangs(table, cut, t);
            if (!shows && At(0.4f)) Sound(EndingAudio.Wet(0), 0.32f, 0.9f, 0.15f);
            if (At(shows ? 4.6f : found ? 1.2f : seconds * 0.8f)) Sound(EndingAudio.Wet(2), 0.38f, 0.85f, 0.2f);
            if (!shows && At(found ? 0.8f : 4.9f)) Sound(EndingAudio.Crack(1), 0.2f, 0.8f, 0.2f);
        });
        if (tool != null) Destroy(tool.gameObject);
    }

    float hung;

    /// <summary>What lies over the table in the cold.</summary>
    void Hangs(Vector3 table, Vector3 cut, float t)
    {
        if (t < 0.02f) hung = 0f;
        if (t < hung) return;
        hung = t + 0.55f;
        var at = table - cut * (0.25f + 0.3f * Random.value) + Vector3.Cross(cut, Vector3.up) * (Random.value - 0.5f) * 0.7f + Vector3.up * 0.10f;
        Puff(at, new Vector3(0.05f, 0.03f, 0.04f), 0.5f, 3.6f, new Color(0.80f, 0.90f, 1f, 0.07f));
    }

    // ---------------------------------------------------------------- how they are now

    /// <summary>What it says when they are up again.</summary>
    Line Wakes() => about == StolenVoices.Cold ? Spoken("Better", "Don't you feel better?")
        : about == StolenVoices.Hot ? Spoken("Trouble", "The fever shall trouble you no more.") : Spoken("Feel", "How do you feel today?");

    /// <summary>In the chair, three hours later, with it beside them.</summary>
    Vector3 Beside()
    {
        Sit();
        Muffle(0.25f);
        World(0.25f, 0.5f);
        RoomLight = 0.7f;
        ScreenLight = 1f;
        Veins = 1f;
        var beside = Floor(seat + toDoor * 0.95f + ahead * 0.05f, 0.6f);
        doctor.Stand(beside, Vector3.ProjectOnPlane(seat - beside, Vector3.up));
        doctor.Act("StandFolded", 0.4f, 0.7f, 0f);
        doctor.Eyes = true;
        glow.enabled = true;
        glow.transform.position = Vector3.Lerp(seat, Monitor, 0.4f) + Vector3.up * 0.2f;
        glow.intensity = DeskLight;
        return beside;
    }

    /// <summary>The same in the monitor's glass: it shows them how well it has gone.</summary>
    IEnumerator Reflected()
    {
        var wakes = Wakes();
        var mirror = Spoken("Mirror", "Look.   Gaze into that mirror.   What do you see there?");
        var cured = new Line(Voice("LineCured", Cured, 0.15f), "You are cured.");
        Sit();
        Muffle(0.25f);
        World(0.1f, 0.5f);
        Veins = 1f;
        Reflect = 1f;
        ScreenOut = true;
        ScreenLight = 0.03f;
        var right = Vector3.Cross(Vector3.up, ahead);
        var beside = right * (Vector3.Dot(right, toDoor) >= 0f ? 1f : -1f);
        doctor.Stand(seat - ahead * 0.62f + beside * 0.62f + Vector3.up * (floorY - seat.y), ahead - beside * 0.2f);
        doctor.Act("StandFolded", 0.4f, 0.7f, 0f);
        doctor.Eyes = true;
        // Whoever sits there now, as only the glass shows them.
        int layer = RoomAfflictions.Current != null && RoomAfflictions.Current.Guest != null ? RoomAfflictions.Current.Guest.Layer : -1;
        var self = layer >= 0 ? Patient(0, seat, ahead, layer) : null;
        if (self != null) Stood = layer;
        var behind = Lamp("Glass", seat + Vector3.up * 0.7f - beside * 1.2f + ahead * 0.45f, new Color(0.92f, 0.96f, 1f), 4.5f, 0f, OnlyThem, seat - ahead * 0.5f + beside * 0.3f, 95f);
        float looks = 1.8f + wakes.Length + 0.9f, sees = looks + mirror.Length + 1.4f;
        yield return Shot(sees + cured.Length + 2.6f, (t, u) =>
        {
            if (At(0f)) Hands(false);
            Deadened(t);
            RoomLight = 0.16f;
            behind.intensity = 6.5f * Smooth(0.6f, 2.4f, t);
            Look(Monitor + Vector3.down * (0.24f - 0.24f * Smooth(looks - 0.4f, looks + 1.6f, t)), 1.6f);
            Roll(7f * (1f - Smooth(looks, looks + 2f, t)), 1.5f);
            Zoom(BaseFov - 16f * Smooth(looks, sees, t), 2f);
            blur = Mathf.Lerp(blur, 0.05f, Smooth(looks + 1f, looks + 3f, t));
            twice = Mathf.Lerp(twice, 0.06f, Smooth(looks + 1f, looks + 3f, t));
            if (self != null)
            {
                // His eyes are where theirs are.
                self.body.transform.position += seat + Vector3.down * 0.05f - ahead * 0.04f - self.body.Mouth;
                self.body.Look(Monitor, 0.4f + 0.5f * Smooth(looks, looks + 1.6f, t));
            }
            // A hand on their shoulder, and its head beside theirs.
            float leans = Smooth(looks - 0.6f, looks + 1.4f, t);
            doctor.Live(1f - leans);
            doctor.Stoop(20f * leans, -3f * leans);
            Puts(Vector3.Dot(right, beside) < 0f, seat - ahead * 0.07f + beside * 0.19f + Vector3.down * 0.17f, ahead * 0.75f + Vector3.down * 0.45f - beside * 0.35f, Vector3.down * 0.9f - ahead * 0.2f, Rests, Goes(looks - 0.8f, looks + 0.6f, t), 0.6f);
            doctor.Watch(t < looks - 0.4f ? eye : Monitor, 0.95f, 0.9f, 8f);
            var ear = eye - ahead * 0.2f + beside * 0.3f;
            if (At(1.8f)) Says(wakes, ear);
            if (At(looks)) Says(mirror, ear);
            if (At(looks + mirror.Length + 0.2f)) { Sound(Moan(1), 0.6f, 0.92f); self?.body.Gape(); }
            if (At(sees)) Says(cured, ear);
            level = 1f - Smooth(sees + cured.Length + 1.9f, sees + cured.Length + 2.5f, t);
        });
        Reflect = 0f;
        Stood = -1;
        behind.enabled = false;
    }

    /// <summary>
    /// The ward goes home, and they with it. In the chair first, looking at what used to be their hands; then up, which isn't
    /// they who do it, out through the door, and down the hall behind the others.
    /// </summary>
    IEnumerator Leaves()
    {
        var wakes = Wakes();
        var cured = new Line(Voice("LineCured", Cured, 0.15f), "You are cured.");
        var much = Spoken("Much", "There's so much to be done.");
        var shuts = Spoken("CloseDoor", "Close the door after you, if you please.");
        // Whom it called on is told so. The others know.
        var next = manner == Manner.Called ? cured : much;
        // The way out, round everything that stands in the hall, and the others' before them.
        var onward = Onward(way, 5.2f);
        Beside();
        candle.enabled = true;
        var (holds, across) = Beside(0.42f, 0.74f);
        // Two of them are waiting for it, whoever they came with.
        while (dead.Count < 2) if (Patient(dead.Count, way.hall, -way.inward) == null) break;
        Dead first = dead.Count > 0 ? dead[0] : null, second = dead.Count > 1 ? dead[1] : null;
        foreach (var one in dead) { one.body.Visible = true; one.walks = false; one.body.Stand(); }
        float gap = onward.Length > 1 ? Mathf.Min(2.6f, Whole(onward) * 0.55f) : 0f;
        if (first != null)
        {
            if (manner == Manner.Rounds) Put(first, way.In(0.9f) - across * 0.12f, -way.inward);
            else Put(first, Along(onward, 0.9f), Along(onward, 1.6f) - Along(onward, 0.9f));
        }
        if (second != null) Put(second, Along(onward, gap), Along(onward, gap + 0.6f) - Along(onward, gap));
        // They see the backs of them.
        float then = 6.0f + wakes.Length + 0.8f, hangs = 4.4f;
        var over_ = Vector3.Cross(Vector3.up, ahead);
        // On the desk before them, wherever there is nothing under them.
        float Top(Vector3 at) => Cast(at + Vector3.up * 0.5f, Vector3.down, 1.2f, out var on) ? on.point.y : at.y;
        (Vector3, Vector3, Vector3) Lying(float way_)
        {
            var at = new Vector3(seat.x, Monitor.y - 0.55f, seat.z) + ahead * (0.33f + 0.02f * way_) + over_ * way_ * 0.20f;
            var fingers = (ahead * 0.94f - over_ * way_ * (0.30f + 0.08f * way_)).normalized;
            float high = Mathf.Max(Top(at), Top(at + fingers * 0.16f));
            return (new Vector3(at.x, high + 0.036f, at.z), (fingers + Vector3.down * 0.04f).normalized, (Vector3.up + over_ * way_ * 0.16f).normalized);
        }
        yield return Shot(then + next.Length + 1.1f, (t, u) =>
        {
            Deadened(t);
            // The head hangs, over the hands. It comes up as if it weighed more than it did.
            if (hands != null)
            {
                hands.Shown = t < hangs + 0.5f;
                hands.AtWrist = true;
                // One of them shuts, and it wasn't they who shut it.
                hands.Lies = At(2.7f) ? Shuts_ : At(3.3f) ? Limp : hands.Lies ?? Limp;
                hands.LiesLeft = Limp;
                hands.Given = Lying(1f);
                hands.GivenLeft = Lying(-1f);
            }
            Look(t < hangs ? Monitor + Vector3.down * (0.74f - 0.10f * Smooth(2f, 4f, t)) - ahead * 0.10f : doctor.Head, t < hangs ? 1.6f : 2.2f);
            Roll(t < hangs ? 7f : 13f, 2f);
            if (manner == Manner.Called) Bow(doctor, t - then - 0.9f, 24f);
            else { doctor.Live(0.8f); doctor.Stoop(8f * Smooth(hangs, hangs + 1.2f, t) - 6f * Smooth(then - 0.4f, then + 0.8f, t)); }
            doctor.Watch(manner == Manner.Called || t < then + 0.3f ? eye : way.frame + Vector3.up * 1.5f, 1f, 0.8f, 10f);
            if (At(2.6f)) Sound(Moan(1), 0.75f, 0.92f);
            if (At(5.2f)) Says(wakes);
            if (At(then)) Says(next);
            foreach (var one in dead) one.body.Look(eye, 0f);
        });

        // ---- up. It isn't they who do it.
        glow.enabled = false;
        doctor.Stand(holds, way.In(0.3f) + ahead * 0.2f - holds);
        doctor.Act("StandFolded", 0.2f, 0.8f, 0f);
        doctor.Eyes = true;
        if (legs != null) legs.LeaveChair(true, Vector3.ProjectOnPlane(seat, Vector3.up), 20f);
        edge.enabled = true;
        edge.transform.position = way.In(1.5f) + Vector3.up * 2.0f;
        edge.intensity = 0.9f;
        edge.range = 3.4f;
        // Out of the door, and as far down the hall as there is time for.
        const float pace = 0.62f, into = 1.9f;
        var line = new System.Collections.Generic.List<Vector3> { seat, way.In(1.15f), way.In(-0.1f) };
        float toHall = Whole(line);
        float hall = Mathf.Min(into, Mathf.Max(0.3f, Whole(onward) - 1.6f));
        for (float s = 0f; s <= hall + 0.01f; s += 0.2f) line.Add(Along(onward, s));
        var path = line.ToArray();
        walk = path;
        float gone = 0f, whole = Whole(path), steps = 0f;
        float reaches = 1.3f + (toHall - 0.9f) / pace, says = Mathf.Max(0.8f, reaches - shuts.Length * 0.65f);
        float ends = 1.3f + whole / pace, firstOn = manner == Manner.Rounds ? -1f : 0.9f, secondOn = gap;
        yield return Shot(ends + 0.6f, (t, u) =>
        {
            veil = 0.9f;
            fade = 0.25f;
            blur = 0.16f;
            twice = 0.14f;
            tunnel = 0.2f;
            lids = 0.12f + 0.2f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 0.9f)), 12f);
            unsteady = 0.5f;
            // Up like something that is lifted, and then a step and a drag.
            float up = Smooth(0.1f, 1.4f, t);
            if (t > 1.2f) gone = Mathf.Min(whole, gone + Time.deltaTime * pace * (0.7f + 0.5f * Mathf.Abs(Mathf.Sin(t * 2.4f))));
            var at = Along(path, gone);
            var further = Along(path, Mathf.Min(whole, gone + 0.8f));
            var heads = Vector3.ProjectOnPlane(further - at, Vector3.up);
            heads = heads.sqrMagnitude > 0.01f ? heads.normalized : Vector3.ProjectOnPlane(Gaze * Vector3.forward, Vector3.up).normalized;
            // The hall's lamps go on ahead of them.
            edge.transform.position = Vector3.Lerp(way.In(1.5f), Along(onward, hall + 1.0f), Smooth(reaches - 0.6f, reaches + 1.6f, t)) + Vector3.up * 2.0f;
            float gait = Mathf.Sin(t * 2.4f) * Smooth(1.2f, 1.9f, t);
            eye = new Vector3(at.x, floorY + Mathf.Lerp(seat.y - floorY, 1.58f, up) - 0.028f * Mathf.Abs(gait), at.z) + Vector3.Cross(Vector3.up, heads) * 0.045f * gait;
            // Their head goes round to it in passing.
            float passing = Smooth(reaches - 2.2f, reaches - 0.9f, t) * (1f - Smooth(reaches - 0.1f, reaches + 0.7f, t));
            Look(Vector3.Lerp(eye + heads * 0.9f + Vector3.down * 0.23f, doctor.Head + Vector3.down * 0.1f, 0.62f * passing), 1.1f);
            roll = 9f + 5f * gait;
            Zoom(BaseFov, 1f);
            if (t > steps && t > 1.2f && gone < whole) { steps = t + Mathf.PI / 2.4f; Sound(OfficeAudio.Step(0, Mathf.RoundToInt(t * 3f)), 0.36f, 0.8f, 0.2f); Sound(OfficeAudio.Scrape(1), 0.07f, 0.8f); }

            // It shows them through: an open hand, low, the way that they are to go.
            var side = Vector3.Cross(Vector3.up, doctor.Forward);
            bool right = Vector3.Dot(side, -way.inward) > 0f;
            float shows = Goes(1.4f, 2.8f, t) * (1f - Goes(reaches + 0.6f, reaches + 1.6f, t));
            doctor.Live(0.8f);
            doctor.Stoop(9f * shows);
            var wayOut = (-way.inward * 0.9f + doctor.Forward * 0.35f).normalized;
            Puts(right, doctor.At + Vector3.up * 1.12f + doctor.Forward * 0.26f - way.inward * 0.36f, wayOut + Vector3.up * 0.08f, (Vector3.up * 0.8f + doctor.Forward * 0.5f - way.inward * 0.1f), HandPose.Open, shows, 0.35f);
            doctor.Watch(eye, 1f, 0.8f, 7f);
            if (At(says)) Says(shuts);

            // They go on before, each on the same way round what stands there.
            float hallLong = Whole(onward);
            if (t > 0.2f) { secondOn = Mathf.Min(hallLong, secondOn + 0.5f * Time.deltaTime); Drags(second, Along(onward, secondOn + 0.25f), 0.5f); }
            if (first != null && t > (manner == Manner.Rounds ? 0.5f : 2.4f))
            {
                // Whoever came in with it has the door before him first.
                if (firstOn < 0f) { if (Drags(first, way.In(-0.1f), 0.55f)) firstOn = 0f; }
                else { firstOn = Mathf.Min(hallLong - 0.9f, firstOn + 0.46f * Time.deltaTime); Drags(first, Along(onward, firstOn + 0.25f), 0.46f); }
            }
            foreach (var one in dead) one.body.Look(eye, 0f);
            if (At(2.0f)) Sound(way.hall + Vector3.up * 1.5f, Moan(0), 0.4f, 0.9f);
            if (At(reaches + 0.9f)) Sound(Moan(1), 0.7f, 0.92f);
            level = 1f - Smooth(ends - 0.5f, ends + 0.4f, t);
        });
        yield return Black(2.2f, t => { if (At(0.4f)) Sound(OfficeAudio.ShutterSlam(), 0.45f, 0.85f, 0f); });
        candle.enabled = edge.enabled = false;
    }

    /// <summary>The way that they go in the end, for whoever checks what stands in it (AgentScripts/ending/Walk049.cs).</summary>
    Vector3[] walk;
}
