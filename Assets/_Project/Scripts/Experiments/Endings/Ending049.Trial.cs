using System.Collections;
using UnityEngine;

/// <summary>
/// SCP-049 out of the chemical chamber: the trial. It has always said that its work would go better with a proper laboratory,
/// assistants, and subjects that are still alive. Now it has all three, and the operator wakes on the floor of the test chamber,
/// under its camera. It is at the desk. It is polite, over the loudspeaker, and it goes about it as they did: one agent, how
/// thick, what the subject does; the next. Their hatch is locked. When they are on their knees it comes in to them, through what
/// they can't breathe, and doesn't mind it; it listens to their chest until there is nothing more to be heard, and makes a note.
/// The room is cleared, and there is another white coat on the same spot.
///   Called    good evening, and that they don't look so very well.
///   Patience  it is its turn now: they have changed places.
///   Examined  it can see them quite well from there. Be calm.
///   Rounds    there is one in the corner who has been through it. Do they know him?
/// </summary>
public sealed partial class Ending049
{
    // The desk's agents that it uses, and how they are let in (ChemicalExperiment).
    const int Solvent = 4, Pesticide = 1, Fogged = 2, Sprayed = 1;

    IEnumerator Trial()
    {
        var desk = experiment as ChemicalExperiment;
        var (spot, lens, to, watches) = Chamber();
        var feed = watches != null ? watches.GetComponent<Camera>() : null;
        float wide = feed != null ? Mathf.Clamp(feed.fieldOfView, 44f, 74f) : 60f;
        var side = Vector3.Cross(Vector3.up, to);
        var speaker = lens + Vector3.down * 0.25f;
        // The way in: a round hatch in the wall, with a wheel on it.
        var hatch = GameObject.Find("GasHatch") is GameObject g && g.GetComponent<Renderer>() is Renderer r ? r.bounds.center : spot - side * 2.4f + Vector3.up * 0.8f;
        var valve = GameObject.Find("GasHatch") is GameObject found_ ? found_.transform : null;
        var bounds = valve != null && valve.GetComponent<Renderer>() is Renderer look_ ? look_.bounds : new Bounds(hatch, Vector3.one);
        hatch.y = spot.y + 0.95f;
        var into = Vector3.ProjectOnPlane(spot - hatch, Vector3.up).normalized;
        // Its own face looks out of the wall that it is in.
        var out_ = Mathf.Abs(into.x) > Mathf.Abs(into.z) || GameObject.Find("GasHatch") != null ? new Vector3(Mathf.Sign(into.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(into.z));
        var before = new Vector3(hatch.x, spot.y, hatch.z) + out_ * 0.60f;
        // It turns on the edge that is further from them, and behind it there is only dark.
        var across = Vector3.Cross(Vector3.up, out_);
        if (Vector3.Dot(across, spot - hatch) > 0f) across = -across;
        float Half(Vector3 along) => Mathf.Abs(Vector3.Dot(bounds.extents, along));
        var hinge = bounds.center + across * Half(across) - out_ * Half(out_) * 0.4f;
        var (shutAt, shutTurn) = valve != null ? (valve.position, valve.rotation) : (hatch, Quaternion.identity);
        void Swings(float open)
        {
            if (valve == null) return;
            // Round towards the room, whichever side that is.
            float way_ = Vector3.Dot(Quaternion.AngleAxis(30f, Vector3.up) * -across, out_) > 0f ? 1f : -1f;
            var turn = Quaternion.AngleAxis(104f * way_ * open, Vector3.up);
            valve.SetPositionAndRotation(hinge + turn * (shutAt - hinge), turn * shutTurn);
        }
        var hole = new GameObject("Hole").transform;
        hole.SetParent(stage, false);
        hole.SetPositionAndRotation(bounds.center - out_ * (Half(out_) - 0.02f), Quaternion.LookRotation(out_));
        EndingProps.Hole(hole, Half(Vector3.up) * 0.86f);
        hole.gameObject.SetActive(false);
        var sinks = Vector3.Lerp(new Vector3(hatch.x, spot.y, hatch.z) + out_ * 1.75f, spot, 0.22f);

        var opens = manner switch
        {
            Manner.Patience => Spoken("MyTurnRadio", "You've been master and jailer long enough.   It's my turn now."),
            Manner.Examined => Spoken("CalmRadio", "Be calm.   You are all right."),
            Manner.Rounds => Spoken("KnowRadio", "You know this man, then?"),
            _ => Spoken("EveningRadio", "Good evening, doctor."),
        };
        var then = manner == Manner.Called ? Spoken("UnwellRadio", "You don't look so very well.") : default;

        doctor.Shown = false;
        // What hangs up there, seen from below: a camera, and that it is on.
        var hangs = new GameObject("Watcher").transform;
        hangs.SetParent(stage, false);
        hangs.SetPositionAndRotation(lens - to * 0.02f, Quaternion.LookRotation(spot + Vector3.up * 1.2f - lens));
        var tally = EndingProps.Watcher(hangs);
        var shows = Lamp("Lens", lens - to * 0.55f + Vector3.up * 0.25f + side * 0.3f, new Color(0.9f, 0.95f, 1f), 1.4f, 0.35f, Everything);
        var over = Lamp("Chamber", spot + Vector3.up * 2.35f + to * 0.4f, new Color(0.90f, 0.96f, 0.92f), 6.5f, 0.6f, Everything);
        // Whoever has been through it: in the corner, on his feet.
        var gone = manner == Manner.Rounds ? Patient(0, spot - to * 1.15f + side * 1.15f, to) : null;

        // ---- they wake.
        yield return Black(2.4f, t =>
        {
            if (At(0.3f)) Sound(SoundBank.Take("Hatch", 0) ?? OfficeAudio.ShutterSlam(), 0.55f, 0.85f, -0.3f);
            if (At(1.6f)) { Muffle(0.35f); Under(AnomalyAudio.Hum(), 0.10f); }
        });
        World(0f, 5f);
        eye = spot + Vector3.up * 0.20f;
        LookNow(spot + to * 1.4f + Vector3.up * 0.12f);
        roll = 74f;
        const float up = 2.8f, hears = 7.4f;
        float after = hears + opens.Length + (then.words != null ? then.Length + 0.9f : 0f), starts = after + 0.5f;
        yield return Shot(starts + 1.2f, (t, u) =>
        {
            level = Smooth(0f, 0.5f, t);
            lids = 1f - Smooth(0.2f, 1.7f, t) * 0.9f + 0.5f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 1.7f)), 14f) * (1f - Smooth(3f, 5f, t));
            blur = 0.4f * (1f - Smooth(1f, 5f, t));
            twice = 0.45f * (1f - Smooth(1.5f, 6f, t));
            tunnel = 0.12f;
            unsteady = 1.4f;
            tally.enabled = Mathf.Repeat(t, 1.1f) < 0.75f;
            breathVolume = 0.24f;
            breathRate = t < 1f ? 0f : 17f + 8f * Smooth(hears, starts, t);
            heartRate = t < 4f ? 0f : 78f + 26f * Smooth(hears, starts, t);
            heartVolume = 0.35f;
            // Up on an elbow, on their knees, on their feet.
            float rise_ = 0.35f * Smooth(up, up + 1.0f, t) + 0.65f * Smooth(up + 1.3f, up + 2.8f, t);
            eye = spot + Vector3.up * Mathf.Lerp(0.20f, 1.56f, rise_) + side * 0.10f * Mathf.Sin(rise_ * Mathf.PI) - to * 0.12f * Mathf.Sin(rise_ * Mathf.PI);
            Roll(74f * (1f - Smooth(up - 0.4f, up + 1.8f, t)) + 3f * Mathf.Sin(t * 0.8f), 0.8f);
            // The floor, the wall, and what is up in the corner of it.
            Look(t < up ? spot + to * 1.4f + Vector3.up * 0.12f : t < up + 1.7f ? hatch + Vector3.down * 0.3f : t < hears - 0.7f ? spot + to * 1.5f + side * 0.7f + Vector3.up * 1.2f : gone != null && t > hears + 1.2f && t < hears + 3.0f ? gone.body.Mouth : lens, t < hears - 0.7f ? 1.4f : 1.0f);
            Zoom(t > hears - 0.4f && (gone == null || t < hears + 1f) ? BaseFov - 26f : BaseFov, 2.6f);
            if (At(up)) Sound(OfficeAudio.Scrape(1), 0.14f, 1.1f);
            if (At(hears - 0.45f)) Sound(speaker, OfficeAudio.Switch(), 0.5f, 0.9f, 12f);
            if (At(hears)) Says(opens, speaker, 0.9f);
            if (then.words != null && At(hears + opens.Length + 0.9f)) Says(then, speaker, 0.9f);
            if (gone != null) gone.body.Look(eye, Smooth(hears + 1f, hears + 2.6f, t));
            if (At(starts)) { desk?.Administer(Solvent, Sprayed, 0.62f); Sound(speaker, OfficeAudio.Latch(), 0.4f, 0.9f, 12f); }
        });

        // ---- the first one. The hatch doesn't open from this side.
        var save = Spoken("BreathRadio", "You'd better save your breath, doctor.");
        const float reaches = 3.6f;
        const float Plate = -0.045f;
        float speaks = 8.4f, second = speaks + save.Length + 0.7f, next = 0.8f, drifts = 0f;
        int beaten = 0, coughs = 0;
        yield return Shot(second + 1.2f, (t, u) =>
        {
            if (At(0f)) { Under(AnomalyAudio.Hiss(), 0.22f); Muffle(0f); }
            tunnel = 0.12f + 0.08f * u;
            blur = 0.05f + 0.10f * u;
            veil = 0.15f * u;
            unsteady = 1.6f;
            tally.enabled = Mathf.Repeat(t, 1.1f) < 0.75f;
            breathRate = 0f;
            heartRate = 104f + 30f * u;
            heartVolume = 0.45f;
            over.intensity = 0.6f;
            Reeks(ref drifts, t, spot, new Color(1f, 0.80f, 0.46f, 0.05f + 0.07f * Smooth(0f, 5f, t)));
            over.color = Color.Lerp(new Color(0.90f, 0.96f, 0.92f), new Color(1f, 0.80f, 0.50f), Smooth(0f, 5f, t));
            // It catches their breath: again and again, and it bends them.
            if (t > next) { next = t + Random.Range(1.7f, 2.5f); Sound(SoundBank.Take("Choke", coughs++ % 6) ?? EndingAudio.Breath(true, coughs % 3), 0.5f, 1f); pitch += 5f; }
            var feet = Vector3.Lerp(spot, before, Smooth(1.0f, reaches, t));
            eye = feet + Vector3.up * (1.56f - 0.05f * Mathf.Abs(Mathf.Sin(t * 4.2f)) * Smooth(1f, 1.4f, t) * (1f - Smooth(reaches - 0.4f, reaches, t)) - 0.10f * u);
            bool beats = t > reaches + 0.2f && t < speaks - 1.7f;
            Look(t < 1.0f ? Vector3.Lerp(lens, spot - side * 2.4f + Vector3.up * 0.9f, t) : t < speaks - 0.1f ? hatch + Vector3.up * 0.35f : lens, t < speaks ? 1.0f : 1.2f);
            Roll(3f * Mathf.Sin(t * 1.1f), 1f);
            // With the sides of both fists; and when it speaks to them there is no strength left in them, and they slip down it with their palms.
            float blow = beats ? Mathf.Pow(Mathf.Max(0f, Mathf.Sin((t - reaches) * 6.6f)), 3f) : 0f;
            if (hands != null)
            {
                hands.Shown = t > reaches - 0.4f && t < speaks;
                hands.AtWrist = true;
                hands.Lag = 0.045f;
                var aside = Vector3.Cross(Vector3.up, -out_);
                var plate = new Vector3(hatch.x, eye.y, hatch.z) + out_ * Plate;
                float weak = Smooth(speaks - 1.7f, speaks - 1.35f, t), slips = Smooth(speaks - 1.3f, speaks + 0.1f, t);
                hands.Lies = hands.LiesLeft = t > speaks - 1.65f ? Presses_ : Shut;
                (Vector3, Vector3, Vector3) On(float way_, float back)
                {
                    var struck = plate + aside * way_ * (0.150f + 0.02f * back) + Vector3.up * (-0.235f + 0.06f * back) + out_ * (0.062f + 0.17f * back);
                    var laid_ = plate + aside * way_ * (0.160f + 0.02f * slips) + Vector3.up * (-0.255f - (0.06f + 0.02f * way_) * slips) + out_ * 0.038f;
                    var up__ = (Vector3.up * 0.88f + out_ * Mathf.Lerp(-0.34f, 0.30f, back) - aside * way_ * 0.14f).normalized;
                    var flat = (Vector3.up * 0.97f - aside * way_ * (0.10f + 0.10f * slips)).normalized;
                    return (Vector3.Lerp(struck, laid_, weak), Vector3.Slerp(up__, flat, weak), Vector3.Slerp((aside * way_ * 0.93f + out_ * 0.30f).normalized, (out_ + aside * way_ * 0.08f).normalized, weak));
                }
                bool left_ = Mathf.FloorToInt((t - reaches) * 6.6f / (2f * Mathf.PI)) % 2 == 0;
                hands.Given = On(1f, left_ ? 0.55f : 1f - blow);
                hands.GivenLeft = On(-1f, left_ ? 1f - blow : 0.55f);
            }
            if (beats && blow > 0.9f && Mathf.FloorToInt((t - reaches) * 6.6f / (2f * Mathf.PI)) >= beaten) { beaten = Mathf.FloorToInt((t - reaches) * 6.6f / (2f * Mathf.PI)) + 1; Sound(hatch, AnomalyAudio.Bang(beaten % 3), 0.16f, 1.5f, 8f); }
            if (At(speaks - 0.4f)) Sound(speaker, OfficeAudio.Switch(), 0.5f, 0.9f, 12f);
            if (At(speaks)) Says(save, speaker, 0.9f);
            // It has seen what there was to see. The next.
            if (At(second)) { desk?.Administer(Pesticide, Fogged, 0.90f); Sound(speaker, OfficeAudio.Latch(), 0.4f, 0.9f, 12f); }
        });
        hands?.Release();

        // ---- the second one. Their legs go first.
        var smell = Spoken("Smell", "What do I smell?");
        var pestilence = new Line(Voice("LinePestilence", Pestilence), "Pestilence.");
        var stops_ = sinks + (new Vector3(hatch.x, spot.y, hatch.z) - sinks).normalized * 0.80f;
        const float opened = 5.4f, enters = 7.7f, low = 1.16f, fours = 0.66f;
        var towards = (new Vector3(hatch.x, 0f, hatch.z) - new Vector3(sinks.x, 0f, sinks.z)).normalized;
        float Ground_ = spot.y;
        float comes = enters + Vector3.Distance(new Vector3(hatch.x, 0f, hatch.z) + out_ * 0.45f, new Vector3(stops_.x, 0f, stops_.z)) / 0.55f + 1.0f, smells = comes + 0.2f, says = smells + smell.Length + 1.5f;
        glow = Lamp("Desk", sinks + Vector3.up * 1.5f, new Color(0.80f, 0.95f, 0.70f), 3.0f, 0f, OnlyThem);
        edge = Lamp("Edge", hatch, new Color(0.85f, 0.95f, 0.75f), 3.0f, 0f, OnlyThem);
        var beyond = Lamp("Beyond", new Vector3(hatch.x, spot.y + 1.15f, hatch.z) - out_ * (Half(out_) - 0.12f), new Color(0.84f, 0.94f, 1f), 6.5f, 0f, Everything, sinks + Vector3.up * 0.35f, 74f, true);
        next = 0.4f;
        yield return Shot(says + pestilence.Length + 0.6f, (t, u) =>
        {
            float sick = Smooth(0f, 5f, t);
            tunnel = 0.20f + 0.10f * sick;
            blur = Mathf.Lerp(0.12f, 0.16f - 0.06f * Smooth(enters, comes, t), sick);
            twice = 0.35f * sick * (1f - 0.7f * Smooth(enters + 1f, comes, t));
            veil = 0.15f + 0.30f * sick;
            unsteady = 1.4f;
            lids = 0.12f + 0.55f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 1.15f + 0.4f)), 10f);
            heartRate = 134f - 34f * Smooth(3f, enters, t);
            heartVolume = 0.5f;
            Reeks(ref drifts, t, spot, new Color(0.62f, 0.76f, 0.30f, 0.14f - 0.05f * Smooth(enters, comes, t)));
            over.color = Color.Lerp(new Color(1f, 0.80f, 0.50f), new Color(0.72f, 0.90f, 0.42f), Smooth(0f, 4f, t));
            if (t > next && t < opened) { next = t + Random.Range(1.4f, 2.2f); Sound(SoundBank.Take("Choke", coughs++ % 6) ?? EndingAudio.Breath(true, coughs % 3), 0.5f - 0.03f * t, 0.94f); pitch += 5f; }
            if (At(opened)) { breathRate = 13f; breathVolume = 0.24f; }
            // Back from the hatch, down on their knees, and on their hands. They look up when there is a hem before them.
            float down = Smooth(1.2f, 1.9f, t), hands_ = Smooth(2.7f, 3.5f, t), up_ = Smooth(enters + 1.0f, enters + 2.5f, t);
            eye = Vector3.Lerp(before, sinks, Smooth(0.2f, 2.6f, t)) + Vector3.up * (Mathf.Lerp(1.46f, low, down) + (fours - low) * hands_ * (1f - up_)) + side * 0.03f * Mathf.Sin(t * 0.9f);
            over.intensity = 0.6f + 1.0f * hands_ * (1f - up_);
            if (hands != null)
            {
                var aside = Vector3.Cross(Vector3.up, towards);
                float weak = 0.012f * Mathf.Sin(t * 2.3f);
                hands.Shown = t > 2.6f && up_ < 0.55f;
                hands.AtWrist = true;
                hands.Lag = 0.09f;
                hands.Lies = hands.LiesLeft = Bears;
                Vector3 On(float way_, float further) => new Vector3(sinks.x, Ground_, sinks.z) + towards * (0.20f + further) + aside * way_ * 0.185f + Vector3.up * (0.040f + 0.35f * (1f - hands_) + 0.30f * up_);
                hands.Given = (On(1f, 0.05f + weak), (towards + aside * 0.10f).normalized, Vector3.up);
                hands.GivenLeft = (On(-1f, -0.03f - weak), (towards - aside * 0.22f).normalized, Vector3.up);
            }
            if (At(1.85f) || At(3.45f)) { Sound(sinks, AnomalyAudio.Thud(1), 0.22f, 1.4f, 6f); pitch += 4f; }
            Roll(8f * sick * Mathf.Sin(t * 0.55f + 1f), 1.4f);
            // The floor. Then there is somebody at the hatch, on the other side of it.
            Look(t < 2.2f ? sinks + towards * 0.8f + Vector3.up * 0.3f : t < opened + 0.4f ? sinks + towards * 0.40f : t < enters + 1.0f ? sinks + towards * 0.62f : doctor.Head + Vector3.down * 0.05f, t < enters + 1.0f ? 1.2f : 1.5f);
            // It has been unlocked from the other side. There is light out there.
            Swings(Goes(opened + 0.1f, opened + 2.0f, t));
            if (At(opened)) hole.gameObject.SetActive(true);
            beyond.intensity = 5f * Smooth(opened + 0.2f, opened + 1.3f, t) * (1f - 0.65f * Smooth(enters + 0.6f, comes, t));
            if (At(opened)) Sound(hatch, SoundBank.Take("Hatch", 1) ?? OfficeAudio.Latch(), 0.6f, 0.9f, 10f);
            if (At(enters - 0.5f)) Under(AnomalyAudio.Hiss(), 0.08f);
            if (At(enters - 0.3f))
            {
                doctor.Stand(new Vector3(hatch.x, spot.y, hatch.z) + out_ * 0.30f, out_);
                doctor.Act("StandFolded", 0.2f, 0.8f, 0f);
                doctor.Eyes = true;
                Blink(null, 0.12f);
            }
            if (t < enters - 0.3f) return;
            // In out of the vapour, at its ease.
            if (Mathf.Repeat(t, 0.22f) < Time.deltaTime) Puff(hatch + out_ * 0.55f + Vector3.up * Random.Range(-0.6f, 0.5f), out_ * 0.22f, 1.0f, 2.4f, new Color(0.66f, 0.74f, 0.40f, 0.10f));
            if (t > enters + 0.4f && !doctor.Walk(stops_, "Stroll", 0.55f, 120f, true)) Tread(doctor);
            Lit(Smooth(enters - 0.2f, comes, t));
            glow.transform.position = eye + Vector3.up * 0.35f + Vector3.Cross(Vector3.up, Ahead) * 0.45f;
            doctor.Live(1f);
            doctor.Stoop(14f * Smooth(comes - 0.4f, says, t));
            // It draws the air in, twice, as if there were nothing the matter with it.
            foreach (float at in new[] { smells - 0.2f, says - 1.2f }) if (t > at && t < at + 0.9f) doctor.Rig?.Breathe(5f * Mathf.Sin((t - at) / 0.9f * Mathf.PI));
            doctor.Watch(t < smells + 0.8f ? eye + Vector3.up * 0.5f + Aside * 0.5f : eye, 1f, 0.8f, 8f, 80f);
            if (At(smells)) Says(smell);
            if (At(says)) Says(pestilence, null, 0.8f);
        });

        hands?.Release();

        // ---- its hand on their chest, and its head aside. In, and out, and in.
        var spare = Spoken("Spare", "You haven't got any to spare now.");
        const float listens = 2.8f, last = listens + 3.6f;
        float stops = last + spare.Length + 0.9f;
        yield return Shot(stops + 1.3f, (t, u) =>
        {
            Vector3 ahead_ = Ahead, aside = Aside;
            float go = Goes(0.3f, 2.1f, t);
            veil = 0.45f;
            blur = 0.10f;
            lids = 0.12f;
            unsteady = 0.8f;
            Reeks(ref drifts, t, spot, new Color(0.62f, 0.76f, 0.30f, 0.06f));
            doctor.Live(0.4f);
            doctor.Stoop(14f + 18f * Smooth(0.4f, 2.2f, t) * (1f - 0.35f * Smooth(last - 0.6f, last + 0.8f, t)));
            Lit(1f);
            float air = Smooth(listens, listens + 1.1f, t) - Smooth(listens + 1.5f, listens + 2.7f, t) + 0.6f * Smooth(last - 0.4f, last + 0.6f, t);
            var chest = eye + ahead_ * (0.23f + 0.012f * air) - aside * 0.045f + Vector3.down * (0.205f - 0.010f * air);
            // Down at the hand, and up again to its face: it has turned that aside, to hear.
            Look(Vector3.Lerp(doctor.Head + Vector3.down * 0.06f, chest, 0.86f * Smooth(0.7f, 1.7f, t) * (1f - Smooth(listens + 0.5f, listens + 1.9f, t))), 0.6f);
            pitch -= 0.35f * air * Time.deltaTime;
            doctor.Watch(t < 1.4f ? eye : t < last ? eye + Vector3.down * 0.35f + aside * 0.5f : eye, 1f, 0.9f, t < last ? 26f : 12f, 80f);
            var hand = Curve(eye + ahead_ * 0.44f - aside * 0.18f + Vector3.down * 0.10f, eye + ahead_ * 0.33f - aside * 0.12f + Vector3.down * 0.16f, chest, go, t);
            Puts(true, hand, Vector3.Slerp((-ahead_ * 0.6f + aside * 0.4f - Vector3.up * 0.2f).normalized, (aside * 0.52f - Vector3.up * 0.80f - ahead_ * 0.26f).normalized, go), Vector3.Slerp((-ahead_ * 0.5f + Vector3.down * 0.8f).normalized, (-ahead_ * 0.95f + Vector3.up * 0.30f).normalized, go),
                HandPose.Lerp(HandPose.Loose, Cups, Goes(0.8f, 1.8f, t)), Goes(0.1f, 1.3f, t), 0.4f);
            if (At(listens - 0.3f)) { breathRate = 0f; Under(null, 0f); }
            if (At(listens)) Sound(EndingAudio.Breath(true, 0), 0.6f, 0.8f);
            if (At(listens + 1.5f)) Sound(EndingAudio.Breath(false, 0), 0.6f, 0.75f);
            if (At(last - 0.4f)) Sound(EndingAudio.Breath(true, 2), 0.4f, 0.7f);
            // That one is never let out.
            if (At(last + 0.5f)) Says(spare);
            heartRate = Mathf.Lerp(96f, 52f, Smooth(listens, stops, t));
            tunnel = 0.26f + 0.10f * Smooth(last, stops, t);
            Dies(t, stops);
        });
        glow.enabled = edge.enabled = false;
        yield return Black(1.6f, t => { if (At(0f)) Under(null, 0f); });

        // ---- the chamber's camera: the trial is over. It is let out again.
        hangs.gameObject.SetActive(false);
        shows.enabled = false;
        if (gone != null) gone.body.Visible = false;
        var fell = spot - side * 0.35f - to * 0.2f;
        var self = Patient(0, fell - side * 0.5f, side * 0.9f + to * 0.45f);
        if (self != null) self.body.Lie();
        doctor.Eyes = false;
        doctor.Stand(spot + side * 0.62f - to * 0.35f, -side + to * 0.55f);
        doctor.Act("StandFolded", 0.3f, 0.8f, 0f);
        over.intensity = 1.6f;
        over.color = new Color(0.90f, 0.96f, 0.92f);
        beyond.intensity = 4f;
        over.shadows = LightShadows.Soft;
        var air_ = Spoken("Air", "You need fresh air, I think.   Depend upon it.");
        Camera00(lens, spot + Vector3.up * 0.75f, "CAM 01   TEST CHAMBER\n+00:21:00\nTRIAL 1:  CONCLUDED", Mathf.Min(wide, 62f));
        yield return Shot(2.8f + air_.Length + 1.4f, (t, u) =>
        {
            if (At(0.02f)) desk?.Administer(Pesticide, Fogged, 0.30f);
            doctor.Live(0.8f);
            doctor.Stoop(10f * (1f - Smooth(1.8f, 3.2f, t)));
            doctor.Watch(t < 2.6f + air_.Length * 0.6f ? fell + Vector3.up * 0.2f : lens, 1f, 1.0f, 8f, 80f);
            if (At(1.2f)) Says(air_, null, 0.75f);
            // The room is cleared, for whoever is next.
            if (At(1.2f + air_.Length * 0.8f)) { desk?.Administer(Pesticide, Fogged, 0f, true); Sound(speaker, AnomalyAudio.Hiss(), 0.35f, 0.8f, 14f); }
            if (t > 2.8f + air_.Length + 1.2f) level = 0f;
        });

        // ---- the desk: its own laboratory.
        Swings(0f);
        hole.gameObject.SetActive(false);
        beyond.enabled = false;
        RoomLight = 0.5f;
        ScreenLight = 1f;
        ScreenOut = false;
        experiment.Screen.Alert(null);
        if (legs != null) legs.LeaveChair(true, Vector3.ProjectOnPlane(seat - ahead * 0.62f + Vector3.Cross(Vector3.up, ahead) * 0.7f, Vector3.up), 40f);
        if (self != null) self.body.Visible = false;
        // Whoever is next.
        var another = Patient(0, spot - side * 0.5f, side * 0.9f + to * 0.45f);
        if (another != null) another.body.Lie();
        var stands = Floor(seat + ahead * 0.02f, 0.4f);
        doctor.Stand(stands, ahead);
        doctor.Act("StandStiff", 0.3f, 0.7f, 0f);
        var journal = new GameObject("Journal").transform;
        journal.SetParent(stage, false);
        EndingProps.Journal(journal);
        var (hung, shine) = DeskCamera(stands + Vector3.up * 1.3f, Monitor);
        Camera00(hung, stands + Vector3.up * 1.35f, Monitor, "CAM 00   CONTROL ROOM\n+03:04:11\nAT THE DESK:  SCP-049");
        float dials = stands.y + 1.02f;
        yield return Shot(5.4f, (t, u) =>
        {
            var right = Vector3.Cross(Vector3.up, ahead);
            // The journal in one hand, the other at a control, and its head at the picture.
            doctor.Live(0.5f);
            doctor.Stoop(9f);
            var book = stands + ahead * 0.40f - right * 0.20f + Vector3.up * (1.18f - stands.y + floorY);
            var top = (ahead * 0.82f + Vector3.up * 0.40f).normalized;
            var page = Vector3.Cross(top, right).normalized;
            if (page.y < 0f) page = -page;
            journal.SetPositionAndRotation(book, Quaternion.LookRotation(top, page));
            Puts(false, book - page * 0.040f, (right * 0.9f + ahead * 0.35f).normalized, page, Cups, 1f, 0.3f);
            Puts(true, stands + ahead * 0.52f + right * (0.20f + 0.05f * Goes(1.9f, 2.7f, t)) + Vector3.up * (dials - stands.y), ahead * 0.8f + Vector3.down * 0.5f - right * 0.2f, Vector3.down, HandPose.Holds, 1f, 0.5f);
            doctor.Watch(t < 1.7f ? book : t < 4.0f ? Monitor : hung, 1f, 1.0f, 9f);
            if (At(2.2f)) Sound(Monitor + Vector3.down * 0.3f, OfficeAudio.Switch(), 0.35f, 0.9f);
            if (t > 5.2f) level = 0f;
        });
        shine.enabled = false;
        journal.gameObject.SetActive(false);

        // ---- and the next.
        var asks = Spoken("FeelRadio", "How do you feel today?");
        Camera00(lens, spot - side * 0.35f + Vector3.up * 0.45f, "CAM 01   TEST CHAMBER\n+03:04:20\nTRIAL 2", 44f);
        over.intensity = 2.6f;
        // The dead man hears it, sits up, and looks where it comes from.
        float hears_ = 1.5f + asks.Length + 0.5f, sits = hears_ + 2.8f;
        yield return Shot(sits + 3.0f, (t, u) =>
        {
            if (another != null) { if (At(hears_)) another.body.Rise(2.8f); another.body.Look(lens, Smooth(sits - 0.2f, sits + 0.7f, t)); }
            if (At(1.1f)) Sound(speaker, OfficeAudio.Switch(), 0.5f, 0.9f, 12f);
            if (At(1.5f)) Says(asks, speaker, 0.9f);
            if (At(hears_ + 0.3f)) Sound(spot, OfficeAudio.Scrape(1), 0.16f, 0.8f, 10f);
            if (At(sits + 1.3f)) { desk?.Administer(Solvent, Sprayed, 0.62f); Sound(speaker, AnomalyAudio.Hiss(), 0.35f, 0.95f, 14f); }
            if (t > sits + 2.7f) level = 0f;
        });
        over.enabled = false;
    }

    /// <summary>What hangs in the air round them, on top of the chamber's own.</summary>
    void Reeks(ref float next, float t, Vector3 spot, Color colour)
    {
        if (t < next && next - t < 1f) return;
        next = t + 0.13f;
        var on = Random.insideUnitCircle * 1.7f;
        // Now somewhere in the room, now before their eyes.
        var at = Random.value < 0.5f ? spot + new Vector3(on.x, 0.2f + 1.2f * Random.value, on.y) : eye + Gaze * new Vector3(on.x * 0.7f, on.y * 0.45f, 1.3f + 1.6f * Random.value);
        at.y = Mathf.Max(at.y, spot.y + 0.15f);
        Puff(at, new Vector3(0.07f, 0.06f, 0.05f), 1.2f, 4f, colour);
    }
}
