using System.Collections;
using UnityEngine;
using float4 = Unity.Mathematics.float4;

/// <summary>
/// SCP-049 out of the phonetic chamber: the interview. So it was with the researcher in its file, in the middle of an ordinary
/// interview and right after it had asked after his health; and it was hours before anybody came. There is no table here and no
/// cure, and nobody gets up again.
///
/// It is on the monitor, in its chamber, where it belongs. The desk says the operator's last transmission once more, and it
/// answers over the loudspeaker. It comes up to the camera, turns it to its own face, and asks after their health. The picture
/// breaks, and comes back with nobody in it. Then it says one thing more, and not over the loudspeaker. Two fingers on the neck
/// from behind, and that is all there is to it: the head goes down on the desk. It presses TRANSMIT for them, and waits for an
/// answer. Three hours later the interview is still open, and it is in its chamber again.
///   Called    good evening, and a bow to the camera.
///   Patience  it is its turn now to ask.
///   Examined  it is at the camera already as the picture comes up. It can see it in their eyes.
///   Rounds    there is somebody with it in there whom the operator knows.
/// </summary>
public sealed partial class Ending049
{
    /// <summary>One finger out, to press something with.</summary>
    static readonly HandPose Presses = new HandPose(new float4(14, 22, 14, -2), new float4(59, 70, 43, 0), new float4(66, 78, 48, 12), new float4(66, 78, 48, 20), new float4(-17, 40, 48, 20), 23, 0.9f);

    IEnumerator Interview()
    {
        var right = Vector3.Cross(Vector3.up, ahead);
        glow = Lamp("Desk", Monitor + Vector3.up * 0.15f, new Color(0.66f, 0.82f, 0.68f), 3.2f, 0f, OnlyThem);
        edge = Lamp("Edge", seat + Vector3.up, new Color(0.62f, 0.74f, 0.9f), 2.6f, 0f, OnlyThem);
        var desk = experiment as PhoneticExperiment;
        var (spot, lens, to, watches) = Chamber();
        var feed = watches != null ? watches.GetComponent<Camera>() : null;
        var (rest, wide) = watches != null ? (watches.rotation, feed.fieldOfView) : (Quaternion.identity, 60f);
        var side = Vector3.Cross(Vector3.up, to);
        var near = new Vector3(lens.x, spot.y, lens.z) - to * 0.86f;
        bool there = manner == Manner.Examined;

        // Its lamps in there: a cold one overhead, one behind it, and what the camera itself gives when somebody stands under it.
        var over = Lamp("Chamber", spot + Vector3.up * 2.6f + to * 1.0f, new Color(0.86f, 0.95f, 1f), 5f, 2.6f, OnlyThem, spot + Vector3.up * 1.2f, 100f, true);
        var rim = Lamp("ChamberRim", spot + Vector3.up * 2.4f - to * 1.3f - side * 0.8f, new Color(0.6f, 0.74f, 0.95f), 4.5f, 4f, OnlyThem, spot + Vector3.up * 1.3f, 100f);
        var ring = Lamp("Lens", lens + side * 0.35f + Vector3.up * 0.05f - to * 0.05f, new Color(0.95f, 0.97f, 1f), 2.4f, 0f, OnlyThem);

        // ---- it is in there.
        yield return Black(1.4f);
        Sit();
        doctor.Stand(there ? near : spot, to);
        doctor.Act("StandFolded", 0.2f, 0.8f, 0f);
        doctor.Eyes = false;
        experiment.Screen.Alert(null);
        // Whom they know: he stands behind it, and has nothing to say.
        var known = manner == Manner.Rounds ? Patient(0, spot - to * 0.55f + side * 0.75f, to) : null;

        var opens = manner switch
        {
            Manner.Called => Spoken("EveningRadio", "Good evening, doctor."),
            Manner.Patience => Spoken("MyTurnRadio", "You've been master and jailer long enough.   It's my turn now."),
            Manner.Rounds => Spoken("KnowRadio", "You know this man, then?"),
            _ => default,
        };
        // The last thing that was said to it, once more, and its answer.
        var (phrase, harsh) = desk != null ? desk.LastWords : (-1, false);
        string asked = "";
        var sent = phrase >= 0 ? desk.LastSaid(out asked) : null;
        var answers = harsh ? Spoken("WordsRadio", "I do not like your words, for they show me that your heart is fierce and evil.") : phrase switch
        {
            1 => Spoken("OlderRadio", "I assure you that I'm a good deal older than I look."),
            2 => Spoken("HelpRadio", "I've come to help you."),
            3 => Spoken("DoctorRadio", "I am a doctor."),
            4 => Spoken("WantRadio", "I want to help you, if I can."),
            _ => Spoken("HereRadio", "Well, here I am."),
        };
        var asks = there ? Spoken("EyesRadio", "Hush.   I can see it in your eyes.") : Spoken("FeelRadio", "How do you feel today?");
        var finds = Spoken("UnwellRadio", "You don't look so very well.");
        var ends = there ? Spoken("Sit", "Sit still.") : Spoken("NoMore", "You need say no more.");
        var speaker = Monitor + Vector3.down * 0.35f + right * 0.3f;

        float first = 1.9f, says = opens.words != null ? first + opens.Length + 0.9f : 1.7f;
        float answered = says + (sent != null ? sent.length + 0.7f : 0f), walks = answered + 0.4f;
        const float pace = 0.62f;
        float comes = there ? 0f : Vector3.Distance(spot, near) / pace + 1.2f, arrives = Mathf.Max(walks + comes, answered + answers.Length + 0.3f);
        float turns = arrives + 0.5f, asking = turns + 1.5f, found = asking + asks.Length + 1.5f, breaks = found + (there ? 0.2f : finds.Length + 1.3f), back = breaks + 0.75f;
        float whisper = back + 3.6f, round = whisper + ends.Length * 0.55f, touch = round + 1.55f;
        // At their shoulder, on the side that they would write with.
        var behind = seat - ahead * 0.62f + right * 0.50f;
        behind.y = floorY;
        float jolt = 0f;
        // Where the feed is on the glass: up on the left of it.
        var picture = Monitor - right * 0.15f + Vector3.up * 0.14f;
        yield return Shot(touch + 1.25f, (t, u) =>
        {
            level = Smooth(0f, 0.6f, t);
            RoomLight = 0.5f - 0.16f * Smooth(walks, arrives, t);
            ScreenLight = 1f;
            if (At(0f)) { World(0.45f, 0.8f); breathRate = 18f; breathVolume = 0.18f; }
            // They lean in to the picture, as one does to somebody who speaks low.
            float close_ = Smooth(0.8f, 5f, t) * 0.5f + 0.5f * Smooth(walks, arrives + 1f, t);
            if (t < back) { Move(Vector3.Lerp(seat, picture - ahead * 0.62f, close_), 1.6f); Look(Vector3.Lerp(Monitor, picture, close_), 0.8f); }
            unsteady = 0.8f;
            heartRate = t > turns ? 84f + 30f * Smooth(turns, breaks, t) : 0f;
            heartVolume = 0.35f;

            // ---- what is on it.
            if (t < breaks + 0.1f)
            {
                bool walking = !there && t > walks;
                if (known != null) { known.body.Look(lens, 0.9f * Smooth(2.2f, 3.4f, t)); if (At(first + 1.2f)) known.body.Twitch(); }
                if (walking) doctor.Walk(near, "Stroll", pace, 150f, true);
                bool stands = there || walking && Vector3.Distance(doctor.At, near) < 0.06f;
                if (stands && !there) doctor.Turn(lens, 60f);
                if (manner == Manner.Called && t < walks) Bow(doctor, t - first + 0.3f, 26f);
                else doctor.Live(0.8f);
                doctor.Watch(t < first ? spot + to * 2f + Vector3.up * 0.9f : lens, 1f, 0.8f, 7f + 5f * Smooth(asking, asking + 1f, t), 80f);
                ring.intensity = 1.5f * Smooth(1.5f, 0.2f, Vector3.Distance(doctor.At, near));
                // A hand to the camera, and it is turned to where its face is.
                float hand = stands ? Goes(arrives - 0.5f, turns, t) * (1f - Goes(turns + 1.0f, turns + 2.0f, t)) : 0f;
                if (hand > 0f) Puts(false, lens + side * 0.17f - to * 0.06f + Vector3.down * 0.13f, (Vector3.up * 0.8f + to * 0.5f).normalized, (-side * 0.9f + to * 0.2f).normalized, HandPose.Loose, hand, 0.5f);
                if (watches != null)
                {
                    float eased = Goes(turns, turns + 1.1f, t);
                    var face = Quaternion.LookRotation(doctor.Head + Vector3.down * 0.03f - lens);
                    watches.rotation = Quaternion.Slerp(rest, face, eased) * Quaternion.Euler(0f, 0f, 5f * eased * (1f - eased) * 4f - 3f * eased);
                    feed.fieldOfView = Mathf.Lerp(wide, 28f, eased);
                }
                if (At(turns)) { jolt = 0.5f; Sound(speaker, OfficeAudio.Scrape(1), 0.22f, 1.35f); }
            }
            if (opens.words != null && At(first)) Says(opens, speaker, 0.9f);
            if (sent != null && At(says)) Say(sent, asked, 0.6f, Monitor, 1f, 0.2f);
            if (At(answered)) Says(answers, speaker, 0.9f);
            if (At(asking)) Says(asks, speaker, 0.9f);
            if (!there && At(found)) Says(finds, speaker, 0.9f);

            // ---- the picture breaks. There is nobody in it after that.
            jolt = Mathf.MoveTowards(jolt, 0f, Time.deltaTime * 0.6f);
            float broken = Smooth(breaks - 0.9f, breaks, t) * (1f - Smooth(back, back + 0.7f, t));
            experiment.Screen.SetGlitch(Mathf.Clamp01(Mathf.Max(jolt, broken)));
            ScreenLight = 1f - 0.8f * Smooth(breaks - 0.1f, breaks, t) * (1f - Smooth(back, back + 0.3f, t));
            if (At(breaks - 0.7f)) Sound(Monitor, AnomalyAudio.Static(), 0.3f);
            if (At(breaks)) { World(0f, 2f); }
            if (At(breaks + 0.2f))
            {
                if (known != null) known.body.Visible = false;
                if (watches != null) { watches.rotation = rest; feed.fieldOfView = wide; }
                over.enabled = rim.enabled = ring.enabled = false;
                doctor.Stand(behind, ahead - right * 0.35f);
                doctor.Act("StandFolded", 0.1f, 0.8f, 0f);
                MakeWay(seat - ahead * 1.4f + right * 0.6f, behind);
                breathRate = 24f;
            }
            if (t < back) return;

            // ---- it is not in there. Whoever looks closely sees it in the glass.
            Reflect = Smooth(back + 0.6f, back + 2.2f, t);
            RoomLight = 0.30f;
            glow.transform.position = Monitor + Vector3.up * 0.1f;
            Lit(0.55f + 0.45f * Smooth(whisper, round + 0.6f, t));
            var ear = eye - ahead * 0.16f + right * 0.24f;
            doctor.Live(0.5f);
            doctor.Stoop(17f * Smooth(back + 1.8f, whisper, t), -3f);
            doctor.Watch(eye, 1f, 0.7f, 12f);
            if (t < round) { Move(seat + (Monitor - seat) * 0.12f, 2.2f); Look(Monitor + Vector3.up * 0.01f, 0.8f); }
            else Look(Vector3.Lerp(doctor.Head, eye + right, 0.25f), 1.9f);
            heartRate = 112f + 22f * Smooth(back, touch, t);
            heartVolume = 0.5f;
            if (At(whisper - 0.35f)) breathRate = 0f;
            if (At(whisper)) Says(ends, ear, 0.95f);
            // Two fingers, from behind.
            float go = Goes(round - 0.2f, touch, t);
            var neck = eye + right * 0.075f + Vector3.down * 0.155f + ahead * 0.02f;
            Puts(false, Curve(eye + right * 0.42f - ahead * 0.02f + Vector3.down * 0.42f, eye + right * 0.33f + ahead * 0.20f + Vector3.down * 0.22f, neck + right * 0.10f + ahead * 0.02f, go, t), Vector3.Slerp((ahead * 0.7f - right * 0.5f + Vector3.up * 0.3f).normalized, (-right * 0.96f + Vector3.up * 0.2f).normalized, go),
                Vector3.Slerp(Vector3.down, (-ahead * 0.6f + Vector3.down * 0.5f).normalized, go), HandPose.Lerp(HandPose.Loose, HandPose.Feels, Goes(round, round + 1f, t)), Goes(round - 0.5f, round + 0.5f, t), 0.4f);
            Dies(t, touch);
        });

        // ---- down. That is the only thing in it that is loud.
        var button = desk != null ? desk.TransmitAt : Monitor - ahead * 0.27f + Vector3.down * 0.81f;
        float top = button.y - 0.03f;
        var laid = new Vector3(seat.x, top + 0.085f, seat.z) + ahead * (Vector3.Dot(button - seat, ahead) - 0.27f) - right * 0.33f;
        var fell = eye;
        yield return Shot(0.75f, (t, u) =>
        {
            fade = 0.55f; tunnel = 0.30f; blur = 0.3f;
            float down = Mathf.Pow(Mathf.Clamp01(t / 0.52f), 2.2f);
            eye = Vector3.Lerp(fell, laid, down);
            Look(laid + right + Vector3.up * 0.1f, 0.5f);
            roll = Mathf.Lerp(0f, 76f, down);
            if (At(0.5f)) { Sound(Monitor + Vector3.down * 0.6f, AnomalyAudio.Thud(0), 0.8f, 1.1f); level = 0f; }
            if (t > 0.52f) level = 0f;
        });
        yield return Black(2.0f, t => { if (At(0.1f)) Under(null, 0f); if (At(1.3f)) Sound(OfficeAudio.Scrape(0), 0.12f, 0.9f, 0.4f); });

        // ---- along the desk. It says for them what they would have said.
        var matters = Spoken("NoMatter", "It does not matter.");
        var name = SoundBank.Take("Phrase", 3);
        float speaks = 3.5f, silent = speaks + (name != null ? name.length : 1.3f) + 2.3f, shuts = silent + matters.Length + 0.3f;
        Reflect = 0f;
        experiment.Screen.SetGlitch(0f);
        var by = new Vector3(seat.x, floorY, seat.z) + ahead * 0.65f + right * 0.34f;
        var nigh = new Vector3(seat.x, floorY, seat.z) + ahead * 0.56f + right * 0.24f;
        doctor.Stand(by, ahead * 0.95f - right * 0.35f);
        doctor.Act("StandStiff", 0.2f, 0.7f, 0f);
        glow.transform.position = laid + Vector3.up * 0.75f - ahead * 0.35f + right * 0.1f;
        eye = laid;
        LookNow(button + right * 0.20f - ahead * 0.10f + Vector3.up * 0.10f);
        yield return Shot(shuts + 1.6f, (t, u) =>
        {
            Deadened(t);
            blur *= 0.55f; twice *= 0.4f; veil = 0.7f; unsteady = 0f; Shaking = 0f;
            eye = laid;
            roll = 76f;
            RoomLight = 0.45f;
            glow.intensity = 1.1f; edge.transform.position = doctor.At + Vector3.up * 2.0f - doctor.Forward * 0.5f; edge.intensity = 1.2f;
            doctor.Live(0.5f);
            // From the button it comes to their head.
            float nears = Goes(speaks + 1.3f, shuts - 0.3f, t);
            doctor.Stand(Vector3.Lerp(by, nigh, nears), Vector3.Slerp((ahead * 0.95f - right * 0.35f).normalized, (ahead * 0.62f - right * 0.78f).normalized, nears));
            doctor.Stoop(35f - 9f * Smooth(speaks + 0.6f, speaks + 1.6f, t) + 12f * Smooth(shuts - 0.8f, shuts + 0.4f, t), 0f);
            doctor.Watch(t < speaks + 0.4f ? button : t < silent - 0.9f ? eye : t < shuts ? Monitor : eye, 1f, 0.8f, 10f);
            // The finger is on the button for as long as it takes, and then it is taken away.
            float press = Goes(1.6f, speaks - 0.15f, t), off = Goes(speaks + 0.5f, speaks + 1.5f, t), shut = Goes(shuts - 0.4f, shuts + 0.9f, t);
            var down = (ahead * 0.45f - right * 0.35f + Vector3.down * 0.82f).normalized;
            var on = button - down * 0.10f + right * 0.034f + ahead * 0.047f + Vector3.down * 0.020f;
            var hand = Vector3.Lerp(Curve(on + right * 0.22f - ahead * 0.16f + Vector3.up * 0.16f, on + Vector3.up * 0.09f, on, press, t), on + right * 0.16f - ahead * 0.20f + Vector3.up * 0.10f, off);
            var lids_ = eye + right * 0.075f + ahead * 0.005f + Vector3.up * (0.085f - 0.035f * Smooth(shuts + 0.5f, shuts + 1.3f, t));
            var over_ = (Vector3.down * 0.93f + ahead * 0.30f - right * 0.18f).normalized;
            Puts(true, Vector3.Lerp(hand, lids_, shut), Vector3.Slerp(down, over_, shut), Vector3.Slerp((-ahead * 0.5f - right * 0.3f + Vector3.down * 0.6f).normalized, (-right * 0.97f + Vector3.up * 0.18f).normalized, shut),
                HandPose.Lerp(Presses, Cups, shut), Goes(0.9f, 1.9f, t) * Mathf.Max(1f - Goes(speaks + 0.8f, speaks + 2.0f, t), Goes(shuts - 0.9f, shuts + 0.2f, t)), 0.45f);
            if (At(speaks - 0.1f)) Sound(button, OfficeAudio.Switch(), 0.6f, 0.9f);
            if (name != null && At(speaks + 0.25f)) Say(name, "What is your name?", 0.6f, Monitor, 1f, 0.3f);
            if (At(silent)) Says(matters, doctor.Head, 0.8f);
            // It shuts their eyes for them.
            lids = Mathf.Max(lids, Smooth(shuts + 0.2f, shuts + 1.0f, t));
        });
        glow.enabled = edge.enabled = false;

        // ---- three hours later. Nobody has come.
        yield return Black(1.5f);
        over.enabled = rim.enabled = true;
        doctor.Stand(spot, to);
        doctor.Act("StandFolded", 0.4f, 0.8f, 0f);
        var self = Patient(0, new Vector3(seat.x, floorY, seat.z), ahead);
        var cheek = laid + right * 0.18f + ahead * 0.02f + Vector3.up * 0.03f;
        if (self != null)
        {
            var arms = self.Arms;
            arms.Sits(new Vector3(cheek.x, floorY + 0.52f, seat.z - 0.05f), ahead, cheek, 1f);
            // One arm on the desk before the face, the other hangs.
            arms.Reach(false, cheek + ahead * 0.10f - right * 0.24f + Vector3.down * 0.035f, (ahead * 0.5f + right * 0.8f), Vector3.down, 1f);
            arms.Reach(true, new Vector3(cheek.x, floorY + 0.40f, cheek.z) + right * 0.36f - ahead * 0.42f, Vector3.down, -right, 1f);
        }
        var stands_ = manner == Manner.Rounds ? Patient(2, Floor(seat - ahead * 0.7f - right * 0.75f, 0.5f), ahead + right) : null;
        if (legs != null) legs.LeaveChair(true, new Vector3(cheek.x, 0f, seat.z + 0.02f), self != null ? 0f : 24f);
        RoomLight = 0.55f;
        var (hung, shine) = DeskCamera(cheek, Monitor);
        Camera00(hung, cheek + Vector3.up * 0.1f, Monitor, "CAM 00   CONTROL ROOM\n+02:59:58\nINTERVIEW IN PROGRESS");
        var again = manner == Manner.Patience ? Spoken("OverRadio", "But that is all over now.") : Spoken("FeelRadio", "How do you feel today?");
        yield return Shot(3.4f + again.Length + 2.2f, (t, u) =>
        {
            ScreenLight = 1f;
            doctor.Live(0.8f);
            // It looks up into its own camera, and asks once more.
            doctor.Watch(t < 1.8f ? spot + to * 2f + Vector3.up * 0.9f : lens, 1f, 0.9f, 9f, 80f);
            if (At(2f)) Label("CAM 00   CONTROL ROOM\n+03:00:00\nINTERVIEW IN PROGRESS");
            if (stands_ != null) stands_.body.Look(cheek, 1f);
            if (At(3.2f)) Says(again, speaker, 0.8f);
            if (t > 3.4f + again.Length + 1.9f) level = 0f;
        });
        over.enabled = rim.enabled = shine.enabled = false;
    }
}
