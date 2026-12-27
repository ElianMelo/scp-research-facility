using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// SCP-049 out of the radiological chamber: the ward. In its file there is a town where it let its patients do the work and wrote
/// down what it saw. It doesn't lift a hand here either.
///
/// There is a camera in the corridor behind the control room, and it sees heat. It shows nobody, and there are steps. Somebody has
/// it show light instead: the corridor is full of them. (The desk's own two emissions: what is as cold as the walls isn't there in
/// the one, and is in the other.) They come up the hall under lamps that go out one after another, into the flashlight, which they
/// don't mind, and there is nowhere to go but the desk. They are many, and they are not rough; they are only not to be stopped.
/// Then they make room, and there it stands, finishing a line. It asks the operator to look at it, and then not to look any more.
/// The camera has one warm shape on the floor afterwards, and then none.
///   Called    good evening: as if it had met them in the hall.
///   Patience  it is its turn now.
///   Examined  it has been standing in the room for as long as they have looked at the door.
///   Rounds    it asks whether they know the one in the white coat.
/// </summary>
public sealed partial class Ending049
{
    const int Many = 7;

    IEnumerator Ward()
    {
        // The door that has the longest hall behind it: here the one straight behind the chair.
        Vector3[] hall = null;
        foreach (var one in Ways())
        {
            var lane = Lane(one.hall, -one.inward, 11f);
            if (hall == null || Whole(lane) > Whole(hall) + 0.5f) { hall = lane; way = one; }
        }
        if (hall == null) { way = AnyWay(); hall = Lane(way.hall, -way.inward, 11f); }
        toDoor = Vector3.ProjectOnPlane(way.frame - seat, Vector3.up).normalized;
        var across = Vector3.Cross(Vector3.up, way.inward);
        Lamps(new Color(0.72f, 0.82f, 0.95f));
        candle.intensity = 0f;
        edge.intensity = 0f;

        // They stand down the hall, two and three abreast where there is room for it.
        var ranks = new[] { (1.5f, -0.16f), (2.4f, 0.34f), (3.0f, -0.36f), (3.9f, 0.12f), (4.6f, -0.40f), (5.3f, 0.38f), (6.1f, 0.0f) };
        float longest = Whole(hall);
        Vector3 Beside_(float far, float aside)
        {
            var on = Along(hall, Mathf.Min(far, longest));
            foreach (float much in new[] { 1f, 0.6f, 0.25f }) if (Bare(on + across * aside * much, 0.27f)) return on + across * aside * much;
            return on;
        }
        for (int i = 0; i < Many; i++) if (Patient(i, Beside_(ranks[i].Item1, ranks[i].Item2), way.inward) == null) break;
        var ward = dead.ToArray();
        foreach (var one in ward) one.body.Visible = false;

        // ---- the camera in the hall. It sees nobody.
        yield return Black(1.2f);
        var hangs = way.hall + way.inward * 0.15f + Vector3.up * 2.28f;
        if (Cast(way.hall + Vector3.up * 1.6f, Vector3.up, 1.6f, out var roof)) hangs.y = Mathf.Min(hangs.y, roof.point.y - 0.18f);
        var shine = Lamp("HallCamera", hangs, Color.white, 13f, 2.4f, Everything, Along(hall, 5f) + Vector3.up * 0.7f, 100f, true);
        Camera00(hangs, Along(hall, Mathf.Min(longest, 5f)) + Vector3.up * 0.75f, "CAM 02   REAR CORRIDOR\nINFRARED\nHEAT SOURCES:  0", 66f);
        warmth = true;
        const float sees = 5.4f;
        yield return Shot(sees + 3.4f, (t, u) =>
        {
            level = 1f;
            shine.intensity = t < sees ? 0.5f : 2.4f;
            // Something walks there.
            for (int i = 0; i < 15; i++)
                if (At(0.8f + i * 0.45f)) { Sound(Along(hall, 4.6f - (i % 5) * 0.7f) + Vector3.up * 0.1f, OfficeAudio.Step(0, i), 0.26f + 0.02f * i, 0.78f, 14f); if (i % 2 == 0) Sound(Along(hall, 4f) + Vector3.up * 0.1f, OfficeAudio.Scrape(i % 3), 0.10f, 0.75f, 14f); }
            if (At(2.9f)) Sound(Along(hall, 4f) + Vector3.up * 1.5f, Moan(0), 0.35f, 0.9f, 14f);
            if (At(sees))
            {
                // The desk has another kind of light, too.
                Sound(OfficeAudio.Switch(), 0.7f, 0.9f);
                Sound(AnomalyAudio.Static(), 0.25f);
                warmth = false;
                tear = 1f;
                Label("CAM 02   REAR CORRIDOR\nVISIBLE LIGHT\nHEAT SOURCES:  0");
                foreach (var one in ward) one.body.Visible = true;
            }
            if (t < sees) return;
            for (int i = 0; i < ward.Length; i++)
            {
                Drags(ward[i], Beside_(0.2f, ranks[i].Item2), 0.34f);
                // One of them has seen the camera.
                ward[i].body.Look(hangs, i == 1 ? Smooth(sees + 0.9f, sees + 1.9f, t) : 0f);
            }
            if (t > sees + 3.2f) level = 0f;
        });
        shine.enabled = false;

        // ---- the operator is on their feet, with a flashlight.
        var back = new Vector3(seat.x, floorY + 1.56f, seat.z) + ahead * 0.24f;
        // Where each of them ends up, round the operator: as near as an arm.
        var rings = new[] { 6f, -34f, 44f, -70f, 80f, -14f, 26f };
        var places = new Vector3[Many];
        var room = Vector3.ProjectOnPlane(back, Vector3.up) + Vector3.up * floorY;
        for (int i = 0; i < Many; i++)
            places[i] = room + Quaternion.AngleAxis(rings[i], Vector3.up) * toDoor * (i < 5 ? 0.62f + 0.06f * (i % 2) : 1.18f);
        // Out of the ring, and out of the way to it.
        MakeWay(p =>
        {
            var from = Vector3.ProjectOnPlane(way.frame - room, Vector3.up);
            var off = Vector3.ProjectOnPlane(p - room, Vector3.up);
            return Mathf.Min(off.magnitude - 1.05f, (off - from * Mathf.Clamp01(Vector3.Dot(off, from) / Mathf.Max(0.01f, from.sqrMagnitude))).magnitude - 0.15f);
        });
        // Those who go furthest round come first, or they would have to go through the others.
        var order = new[] { 3, 4, 1, 2, 0, 5, 6 };
        for (int n = 0; n < ward.Length; n++) { var at = Beside_(0.35f + n * 0.72f, n % 2 == 0 ? 0.22f : -0.24f); Put(ward[order[n]], at, way.inward); ward[order[n]].walks = false; }
        var through = new bool[Many];
        torch = new GameObject("Torch").transform;
        torch.SetParent(stage, false);
        EndingProps.Torch(torch);
        torch.gameObject.SetActive(false);
        beam = Lamp("Beam", eye, new Color(1f, 0.96f, 0.86f), 11f, 0f, Everything, null, 38f, true);
        var spill = Lamp("Spill", eye, new Color(1f, 0.96f, 0.86f), 2.6f, 0f, OnlyThem | Room);
        Clear();
        Sit();
        eye = Vector3.Lerp(seat, back, 0.6f);
        const float closes = 10.6f, falls = 13.0f;
        var gaze = way.frame + Vector3.up * 1.4f;
        LookNow(Monitor + Vector3.down * 0.2f);
        var lamps = new List<HallLamp>();
        foreach (var lamp in office.Lamps) if (lamp != null) lamps.Add(lamp);
        lamps.Sort((a, b) => Vector3.Distance(b.Point, way.frame).CompareTo(Vector3.Distance(a.Point, way.frame)));
        Vector3 dropped = room + across * 0.45f + toDoor * 0.35f + Vector3.up * 0.035f, lies = dropped + toDoor * 0.25f + across * 0.2f;
        // It stands in the door when they make room.
        var stands = manner == Manner.Examined ? Floor(way.In(0.55f) + across * 0.75f, 0.4f) : way.In(0.35f);
        float jostle = 0f, bright = 0f;
        // They would only trip over it.
        if (legs != null) legs.LeaveChair(false, seat, 0f);
        yield return Shot(falls + 2.5f, (t, u) =>
        {
            level = Smooth(0f, 0.35f, t);
            RoomLight = 0.30f - 0.16f * Smooth(2f, 8f, t);
            ScreenLight = 0.5f;
            if (At(0f)) { World(0.35f, 1f); breathRate = 30f; breathVolume = 0.34f; }
            heartRate = 104f + 46f * Smooth(1f, falls, t);
            heartVolume = 0.5f;
            unsteady = 1.5f + 1.2f * Smooth(6f, closes, t);
            // The lamps in the hall, one after another, up to the door.
            for (int i = 0; i < lamps.Count; i++) if (At(1.2f + 5.2f * i / Mathf.Max(1, lamps.Count - 1))) lamps[i].Trip();

            // ---- they come.
            for (int n = 0; n < ward.Length; n++)
            {
                int i = order[n];
                var one = ward[i];
                if (t < 0.5f + 0.25f * n) continue;
                // In by the door, one behind the other, and then each to his side.
                float pace = Mathf.Lerp(0.56f, 0.74f, Mathf.Clamp01(n / 5f)) + 0.12f * Smooth(6f, closes, t);
                if (!through[i])
                {
                    var door = way.In(0.25f) + across * (n % 2 == 0 ? 0.10f : -0.10f);
                    if (Drags(one, door, pace) || Vector3.Dot(one.at - way.In(0.15f), way.inward) > 0f) through[i] = true;
                }
                else if (Drags(one, places[i], pace)) Put(one, one.at, Vector3.RotateTowards(one.forward, Vector3.ProjectOnPlane(eye - one.at, Vector3.up).normalized, 2f * Time.deltaTime, 0f));
                one.body.Look(eye, Smooth(3f, 5f, t));
                one.body.Stoop(14f * Smooth(falls + 0.4f, falls + 1.8f, t));
                // Hands: on their sleeves, on their coat, over their shoulders.
                if (i >= 5) continue;
                float out_ = Smooth(closes - 0.8f + 0.25f * n, closes + 0.9f + 0.25f * n, t);
                if (out_ <= 0f) continue;
                Holds(one, i, out_, t);
            }
            for (int i = 0; i < 26; i++)
                if (At(0.6f + i * 0.41f)) Sound(way.In(-1.6f + i * 0.08f) + Vector3.up * 0.1f, OfficeAudio.Step(0, i), 0.30f, 0.76f + 0.05f * (i % 3), 12f);
            foreach (float at in new[] { 3.1f, 5.6f, 7.9f, 9.7f }) if (At(at)) Sound(way.In(at * 0.12f - 0.8f) + Vector3.up * 1.5f, Moan(Mathf.RoundToInt(at)), 0.5f, 0.88f, 14f);

            // ---- the flashlight goes from one face to the next. It has always helped.
            var first = ward.Length > 0 ? ward[order[0]].body.Mouth : way.frame + Vector3.up * 1.5f;
            var second = ward.Length > 1 ? ward[order[1]].body.Mouth : way.frame + Vector3.up * 1.4f + across * 0.3f;
            var third = ward.Length > 4 ? ward[0].body.Mouth : way.frame + Vector3.up * 1.4f - across * 0.3f;
            gaze = t < 1.4f ? way.frame + Vector3.up * 1.2f : t < 3.4f ? first : t < 5.2f ? second : t < 6.6f ? third : t < 8.4f ? first : t < 10f ? second : third;
            if (t < falls) { Move(back, 1.8f); Look(gaze, t < 1.6f ? 1.5f : 0.75f); }
            if (At(1.0f)) Sound(OfficeAudio.Switch(), 0.5f, 1.3f);
            float lit = Smooth(1.0f, 1.05f, t);
            // Out of breath: the beam is not steady.
            if (t < falls)
            {
                var at_ = eye + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0.20f, -0.24f, 0.18f);
                beam.transform.SetPositionAndRotation(at_, Quaternion.LookRotation(gaze + new Vector3(Mathf.Sin(t * 7.1f), Mathf.Sin(t * 5.3f), 0f) * 0.03f - at_));
                // Whoever is close takes the light: it is all on him, and behind him it goes dark.
                float near = 3f;
                foreach (var one in ward) if (Vector3.Angle(beam.transform.forward, one.body.Mouth + Vector3.down * 0.15f - at_) < 34f) near = Mathf.Min(near, Vector3.Distance(one.body.Mouth + Vector3.down * 0.15f, at_));
                bright = Mathf.Lerp(bright, Mathf.Clamp(3.2f * near * near, 1.5f, 26f), 1f - Mathf.Exp(-5f * Time.deltaTime));
                beam.intensity = bright * lit;
                spill.transform.position = at_ + (gaze - at_).normalized * 0.4f;
                spill.intensity = 0.30f * lit;
                glow.intensity = 0.35f * Smooth(5f, 8f, t);
                // They pull.
                jostle = Smooth(closes, falls, t);
                eye += new Vector3(Mathf.Sin(t * 6.1f), 0.5f * Mathf.Sin(t * 8.3f), Mathf.Sin(t * 4.7f)) * 0.010f * jostle;
                Roll(5f * jostle * Mathf.Sin(t * 3.1f), 0.4f);
                if (At(closes + 0.7f)) { breathRate = 40f; breathVolume = 0.42f; }
                return;
            }

            // ---- down, not quickly: they are put down.
            if (At(falls)) { Sound(dropped, OfficeAudio.Latch(), 0.5f, 1.2f); torch.gameObject.SetActive(true); }
            if (At(falls + 0.45f)) Sound(lies, OfficeAudio.Scrape(1), 0.25f, 1.5f);
            float roll_ = Smooth(falls, falls + 1.3f, t);
            var rests = Vector3.Lerp(dropped, lies, roll_);
            var aims = Vector3.Slerp((across * 0.8f + toDoor * 0.5f).normalized, (stands + Vector3.up * 1.05f - lies).normalized, roll_);
            torch.SetPositionAndRotation(rests, Quaternion.LookRotation(aims) * Quaternion.Euler(0f, 0f, 300f * roll_));
            beam.transform.SetPositionAndRotation(rests + aims * 0.1f + Vector3.up * 0.02f, Quaternion.LookRotation(aims));
            beam.intensity = 12f;
            beam.spotAngle = 62f;
            spill.transform.position = rests + Vector3.up * 0.5f;
            spill.intensity = 0.7f;
            glow.intensity = 0.35f;
            Move(room + ahead * 0.10f + Vector3.up * 0.66f, 2.4f);
            Look(room + toDoor * 0.6f + Vector3.up * 1.55f, 1.6f);
            Roll(9f, 1.6f);
            if (At(falls + 1.6f)) World(0f, 1.2f);
        });

        // ---- they stop, all of them at once, and make room. It hasn't been looking.
        doctor.Stand(stands, manner == Manner.Examined ? seat - stands : way.inward);
        doctor.Act("StandFolded", 0.1f, 0.7f, 0f);
        doctor.Eyes = true;
        doctor.EyeLight = 0.7f;
        var journal = new GameObject("Journal").transform;
        journal.SetParent(stage, false);
        EndingProps.Journal(journal);
        var pen = new GameObject("Pen").transform;
        pen.SetParent(stage, false);
        EndingProps.Pen(pen);
        var opens = manner switch
        {
            Manner.Patience => Spoken("MyTurn", "You've been master and jailer long enough.   It's my turn now."),
            Manner.Examined => Spoken("Sit", "Sit still."),
            Manner.Rounds => Spoken("Know", "You know this man, then?"),
            _ => new Line(Voice("LineEvening", Evening, 0.35f), "Good evening, doctor."),
        };
        var look = Spoken("LookEyes", "Look at me.   Look in my eyes.");
        var shut = Spoken("Close", "Close your eyes.   Close them fast.");
        float opened = 5.0f, looks = opened + opens.Length + 1.1f, closed = looks + look.Length + 1.0f, dark = closed + shut.Length + 0.15f;
        var lantern = Lamp("Reading", stands + Vector3.up, new Color(1f, 0.93f, 0.80f), 2.4f, 0f, OnlyThem);
        // They make room towards it, wherever it is.
        float turned = Vector3.SignedAngle(toDoor, Vector3.ProjectOnPlane(stands - room, Vector3.up), Vector3.up);
        var parted = new Vector3[Many];
        for (int i = 0; i < Many; i++)
        {
            float to_ = rings[i] + (i == 0 ? 34f : i == 5 ? -30f : i == 6 ? 40f : i == 1 ? -12f : i == 2 ? 12f : 0f);
            // Those at the back don't step into the furniture: further round, or a little nearer.
            for (int k = 0; k < 12; k++)
            {
                parted[i] = room + Quaternion.AngleAxis(turned + to_ + Mathf.Sign(to_) * 11f * (k / 2), Vector3.up) * toDoor * (i < 5 ? 0.80f : k % 2 == 0 ? 1.30f : 1.12f);
                if (i < 5 || Bare(parted[i], 0.26f)) break;
            }
        }
        yield return Shot(dark + 1.3f, (t, u) =>
        {
            RoomLight = 0.14f;
            ScreenLight = 0.4f;
            if (At(0f)) { World(0f, 2f); breathRate = 26f; breathVolume = 0.3f; }
            heartRate = 128f - 22f * Smooth(0f, dark, t);
            // The two before it step aside, and none of them looks at the operator any more.
            float parts = Smooth(0.8f, 2.6f, t);
            for (int i = 0; i < ward.Length; i++)
            {
                var one = ward[i];
                Drags(one, Vector3.Lerp(places[i], parted[i], parts), 0.5f);
                Put(one, one.at, Vector3.RotateTowards(one.forward, Vector3.ProjectOnPlane(eye - one.at, Vector3.up).normalized, 1.5f * Time.deltaTime, 0f));
                one.body.Look(t < closed ? doctor.Head : eye, 1f);
                one.body.Stoop(14f * (1f - parts) + 26f * Smooth(closed, dark, t) * (i < 3 ? 1f : 0.3f));
                if (i >= 5) continue;
                if (t < closed) { Holds(one, i, i < 3 ? 1f - Smooth(0.4f, 1.6f, t) : 1f, t); continue; }
                // Their hands, over the operator's eyes: they have been told to help.
                if (i == 1 || i == 2)
                {
                    bool with = i == 1;
                    float over = Goes(closed + 0.5f, dark + 0.3f, t);
                    var fwd = Vector3.ProjectOnPlane(Gaze * Vector3.forward, Vector3.up).normalized;
                    var side = Vector3.Cross(Vector3.up, fwd) * (Vector3.Dot(one.at - eye, Vector3.Cross(Vector3.up, fwd)) > 0f ? 1f : -1f);
                    var hand = eye + Gaze * Vector3.forward * Mathf.Lerp(0.34f, 0.10f, over) + side * Mathf.Lerp(0.26f, 0.035f, over) + Vector3.down * (0.10f * (1f - over) - 0.012f);
                    one.Arms.Reach(with, hand, -side + Vector3.up * 0.25f, -(Gaze * Vector3.forward), Smooth(closed, closed + 0.9f, t));
                    one.Arms.Reach(!with, hand, -side, Vector3.down, 0f);
                }
            }
            // There it is, finishing a line.
            doctor.Live(0.7f);
            doctor.Stoop(5f);
            var fore = doctor.Forward;
            var right_ = Vector3.Cross(Vector3.up, fore);
            float down = Goes(looks - 0.8f, looks + 0.5f, t);
            var book = doctor.At + Vector3.up * (1.17f - 0.14f * down) + fore * 0.34f - right_ * 0.07f;
            var top = (fore * 0.80f + Vector3.up * 0.42f).normalized;
            var page = Vector3.Cross(top, right_).normalized;
            if (page.y < 0f) page = -page;
            Puts(false, book - page * 0.040f, (right_ * 0.9f + fore * 0.35f).normalized, page, Cups, 1f, 0.3f);
            // Line after line: across, and back.
            float line = Mathf.Repeat(t * 0.55f, 1f), lift = 1f - Smooth(opened - 0.9f, opened - 0.5f, t);
            var nib = book + right_ * (0.02f + 0.105f * Mathf.Min(line * 1.15f, 1f)) + top * (0.045f - 0.0135f * Mathf.Floor(t * 0.55f)) + page * (0.018f + 0.03f * (1f - lift) + 0.012f * Smooth(0.88f, 0.95f, line));
            nib += top * 0.004f * Mathf.Sin(t * 23f) * lift;
            var holds = (nib + right_ * 0.03f - top * 0.05f + page * 0.07f);
            Puts(true, holds, (-right_ * 0.42f + top * 0.62f - page * 0.45f).normalized, (-right_ * 0.6f - page * 0.75f).normalized, HandPose.Holds, 1f, 0.35f);
            journal.SetPositionAndRotation(book, Quaternion.LookRotation(top, page));
            var slant = (-page * 0.78f - right_ * 0.42f + top * 0.12f).normalized;
            pen.SetPositionAndRotation(nib - slant * 0.043f, Quaternion.LookRotation(slant));
            doctor.Watch(t < opened - 0.7f ? book : t < closed + 0.6f ? eye : book, 1f, 0.8f, 6f);
            lantern.transform.position = doctor.At + fore * 0.75f + Vector3.up * 0.75f + right_ * 0.35f;
            lantern.intensity = 1.0f * Smooth(0.9f, 2.6f, t);
            edge.transform.position = doctor.At - fore * 0.6f + Vector3.up * 2.1f - right_ * 0.4f;
            edge.intensity = 1.5f * Smooth(0.6f, 2f, t);
            edge.range = 2.6f;
            if (t > 2.2f && t < opened - 0.8f && Mathf.Repeat(t, 0.45f) < Time.deltaTime) Sound(book, OfficeAudio.Scrape(2), 0.025f, 2.6f, 5f);
            if (At(opened - 1.3f)) Sound(book, SoundBank.Take("UiPage"), 0.35f, 0.9f, 8f);

            Look(Vector3.Lerp(room + toDoor * 0.6f + Vector3.up * 1.55f, doctor.Head, Smooth(0.9f, 2.4f, t)), 1.4f);
            Roll(4f, 2f);
            Zoom(BaseFov - 20f * Smooth(2.4f, looks, t) + 10f * Smooth(closed, dark, t), 1.8f);
            beam.intensity = 12f - 6f * Smooth(3f, 9f, t) - (Mathf.PerlinNoise(t * 9f, 3f) > 0.72f ? 4f : 0f);
            if (At(opened)) Says(opens);
            if (At(looks)) Says(look);
            if (At(closed)) Says(shut);
            lids = 0.30f * Smooth(closed + 0.6f, dark - 0.5f, t) + 0.70f * Smooth(dark - 0.25f, dark + 0.35f, t);
            if (At(dark - 0.2f)) breathRate = 0f;
            Dies(t, dark + 0.1f);
        });
        journal.gameObject.SetActive(false);
        pen.gameObject.SetActive(false);
        torch.gameObject.SetActive(false);
        beam.enabled = spill.enabled = lantern.enabled = candle.enabled = glow.enabled = edge.enabled = false;
        var until = Spoken("Until", "You will not look until I say.");
        yield return Black(1.0f + until.Length + 1.0f, t => { if (At(0.9f)) Says(until, eye + toDoor * 0.5f, 0.7f); });
        if (hands != null) hands.Shown = false;

        // ---- what the camera has of it: one of them is warm.
        doctor.Shown = false;
        foreach (var one in ward) one.body.Visible = false;
        var bed = Floor(seat + toDoor * 0.62f, 0.5f);
        var self = Patient(0, bed - toDoor * 0.3f, -toDoor);
        if (self != null) self.body.Lie();
        if (legs != null) legs.LeaveChair(true, Vector3.ProjectOnPlane(seat - ahead * 0.1f + Vector3.Cross(Vector3.up, ahead) * 0.85f, Vector3.up), 40f);
        var (hung, night) = DeskCamera(bed + Vector3.up * 0.5f, bed + toDoor * 0.8f + Vector3.up);
        night.intensity = 0.35f;
        RoomLight = 0.05f;
        ScreenLight = 0.12f;
        var fever = Lamp("Warm", bed + Vector3.up * 0.9f, Color.white, 2.4f, 5f, OnlyThem);
        var skin = Lamp("WarmToo", bed + Vector3.up * 0.8f + ahead * 0.8f, Color.white, 2.4f, 3f, OnlyThem);
        Camera00(hung, bed + Vector3.up * 0.55f, "CAM 00   CONTROL ROOM\n+00:04:00\nHEAT SOURCES:  1", 66f);
        warmth = true;
        Hands(false);
        const float shows = 6.6f;
        var calls = Spoken("LookMe", "Look at me.");
        yield return Shot(shows + 4.8f, (t, u) =>
        {
            // It goes out of them as it goes out of a cup.
            int hour = t < 1.8f ? 0 : t < 3.2f ? 1 : t < 4.6f ? 2 : 3;
            float warm = hour switch { 0 => 1f, 1 => 0.38f, 2 => 0.10f, _ => 0f };
            if (t < shows) { fever.intensity = 6f * warm; skin.intensity = 4f * warm; }
            if (At(1.8f)) { tear = 0.8f; Label("CAM 00   CONTROL ROOM\n+00:50:00\nHEAT SOURCES:  1"); }
            if (At(3.2f)) { tear = 0.8f; Label("CAM 00   CONTROL ROOM\n+01:40:00\nHEAT SOURCES:  1"); }
            if (At(4.6f)) { tear = 0.8f; Label("CAM 00   CONTROL ROOM\n+03:00:00\nHEAT SOURCES:  0"); }
            if (At(shows))
            {
                Sound(OfficeAudio.Switch(), 0.7f, 0.9f);
                Sound(AnomalyAudio.Static(), 0.25f);
                warmth = false;
                tear = 1f;
                fever.enabled = skin.enabled = false;
                night.intensity = 3f;
                Label("CAM 00   CONTROL ROOM\nVISIBLE LIGHT\nHEAT SOURCES:  0");
                // They haven't gone anywhere. And there is one more of them.
                for (int i = 0; i < ward.Length; i++)
                {
                    var spot = Floor(room + Quaternion.AngleAxis(-100f + 200f * i / (Many - 1), Vector3.up) * toDoor * (1.05f + 0.35f * (i % 2)), 0.5f);
                    ward[i].body.Visible = true;
                    Put(ward[i], spot, bed - spot);
                    ward[i].walks = false;
                    ward[i].body.Stoop(0f);
                    foreach (bool r in new[] { true, false }) ward[i].Arms.Reach(r, spot, Vector3.down, Vector3.back, 0f);
                    ward[i].body.Stand();
                }
                if (self != null)
                {
                    self.body.Visible = false;
                    self = Patient(0, bed, hung - bed);
                }
            }
            if (t < shows) return;
            // It has only to say so.
            if (At(shows + 1.3f)) Says(calls, hung, 0.7f);
            foreach (var one in dead) if (one.body.Visible) one.body.Look(hung, Smooth(shows + 1.9f, shows + 2.7f, t));
            if (At(shows + 3.4f)) Sound(bed + Vector3.up * 1.5f, Moan(2), 0.4f, 0.9f);
            if (t > shows + 4.6f) level = 0f;
        });
        night.enabled = false;
    }

    /// <summary>How each of the ones who are nearest has hold of them. They are not rough.</summary>
    void Holds(Dead one, int who, float much, float t)
    {
        var fwd = Vector3.ProjectOnPlane(Gaze * Vector3.forward, Vector3.up).normalized;
        var right = Vector3.Cross(Vector3.up, fwd);
        var from = Vector3.ProjectOnPlane(one.at - eye, Vector3.up).normalized;
        float aside = Vector3.Dot(from, right);
        var sway = new Vector3(0f, 0.008f * Mathf.Sin(t * 2.1f + who), 0f);
        // One hand to the arm that is on his side, the other to the coat or the shoulder.
        var sleeve = eye + right * (Mathf.Sign(aside == 0f ? 1f : aside) * 0.24f) + fwd * 0.10f + Vector3.down * 0.36f + sway;
        var coat = eye + right * aside * 0.12f + fwd * 0.17f + Vector3.down * (0.24f + 0.03f * who) + sway;
        var shoulder = eye + right * (Mathf.Sign(aside == 0f ? 1f : aside) * 0.19f) + fwd * 0.02f + Vector3.down * 0.17f + sway;
        bool near = aside > 0f;
        one.Arms.Reach(!near, who < 3 ? coat : sleeve, (-from + Vector3.down * 0.1f).normalized, (-from * 0.4f + Vector3.down).normalized, much);
        one.Arms.Reach(near, who % 2 == 0 ? shoulder : sleeve, (-from + Vector3.up * 0.15f).normalized, Vector3.down, much * (who == 0 ? 0f : 1f));
    }

    Transform torch;
    Light beam;
}
