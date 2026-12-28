using System.Collections;
using UnityEngine;

/// <summary>
/// SCP-650 out of the thermal chamber. Its test log has it soaking up heat and staying warm for days, and the camera that sees heat
/// showing only the places that it has left. So the operator freezes, and nothing else does: the room is at twenty-one degrees on every
/// picture that the camera takes of it, and white with frost in their own eyes. Behind them the marks of two warm feet come nearer.
/// Then the lamps go, and there is one place on the floor that isn't frozen, and it stands there. It does nothing at all. They get down
/// on their knees and put their arms round it themselves, because it is warm. It is: with them.
/// (Game additions: that it can take the warmth out of somebody, and that it holds them.)
/// </summary>
public sealed partial class Ending650
{
    float exhales;

    /// <summary>Their own breath, standing in the air before them.</summary>
    void Steams(float every, float thick, float volume)
    {
        if (Time.time < exhales) return;
        exhales = Time.time + every;
        Sound(EndingAudio.Breath(false, Random.Range(0, 3)), volume, 0.86f);
        var out_ = Gaze * Vector3.forward;
        for (int i = 0; i < 4; i++)
            Puff(eye + out_ * (0.17f + 0.05f * i) + Vector3.down * 0.10f, out_ * (0.34f + 0.05f * i) + Vector3.down * 0.05f + Random.insideUnitSphere * 0.03f, 0.09f + 0.05f * i, 1.1f + 0.25f * i, new Color(0.80f, 0.88f, 1f, thick * (0.40f - 0.06f * i)));
    }

    IEnumerator Warmth()
    {
        bool hot = about == StolenVoices.Hot;
        var way = AnyWay();
        var home = Vector3.ProjectOnPlane(seat, Vector3.up) + Vector3.up * floorY;
        statue = Actor(Everything | OnlyIt);
        var arms = StatueArms.On(statue);
        statue.Shown = false;
        RoomMelt.Spare(statue.Root);
        yield return Black(0.1f);

        // Where it will be standing: a step from the chair, with room round it for somebody on their knees.
        var place = Clearest(home, 1.05f, 1.7f, 0.62f);
        MakeWay(at => Mathf.Min(Off(at, place, place) - 0.62f, Off(at, home, place) - 0.1f));
        var facing = Vector3.ProjectOnPlane(home - place, Vector3.up).normalized;
        var aside = Vector3.Cross(Vector3.up, facing);
        var knees = place + facing * 0.60f;

        // The way that it has come: in at the door, behind the chair, and there.
        var behind = Floor(home - ahead * 0.80f, 0.5f);
        var first = way.In(0.40f);
        var trail = new[] { first, Vector3.Lerp(first, behind, 0.34f), Vector3.Lerp(first, behind, 0.68f), behind, place };
        var steps = new Mark[trail.Length];
        for (int i = 0; i < trail.Length; i++)
        {
            trail[i].y = floorY;
            var to = Vector3.ProjectOnPlane((i == 4 ? home : i == 3 ? home : trail[i + 1]) - trail[i], Vector3.up).normalized;
            steps[i] = Marks(Feet_, Left.Warm, trail[i], Vector3.down, to, new Vector3(0.9f, 0.9f, 0.10f), new Color(0.80f, 0.80f, 0.80f), new Color(0.16f, 0.16f, 0.16f));
        }
        // How warm each of them still is, that many seconds after it was left.
        void Left_(int i, float since, float strength = 1f) { if (steps[i] != null) steps[i].Strength = since < 0f ? 0f : strength * Mathf.Exp(-since * 0.42f); }
        void NoSteps() { foreach (var s in steps) if (s != null) s.Strength = 0f; }

        // The operator, as the desk's camera has them.
        var self = Themselves(home, ahead);
        var limbs = self != null ? DeadLimbs.On(self) : null;
        var hips = home + Vector3.up * 0.53f - ahead * 0.10f;
        if (limbs != null)
        {
            // Bent over their own hands, which they hold before their mouth.
            var bent = hips + Vector3.up * 0.60f + ahead * 0.25f;
            limbs.Sits(hips, ahead, bent, 0f);
            var right_ = Vector3.Cross(Vector3.up, ahead);
            foreach (bool r in new[] { true, false }) limbs.Reach(r, bent + ahead * 0.17f + Vector3.down * 0.06f + right_ * (r ? 0.04f : -0.04f), Vector3.up + ahead * 0.2f, right_ * (r ? -1f : 1f), 1f);
        }
        var (hung, night) = DeskCamera(home + Vector3.up * 0.7f, Vector3.Lerp(first, behind, 0.4f));
        var warm = Lamp("Warm", home + Vector3.up * 1.0f + ahead * 0.9f, Color.white, 2.6f, 0f, OnlyThem);
        var warmer = Lamp("Warmer", home + Vector3.up * 1.5f - ahead * 0.7f, Color.white, 2.6f, 0f, OnlyThem);
        night.enabled = false;
        void Heat(bool on)
        {
            night.enabled = on;
            night.intensity = 0.14f;
            RoomLight = on ? 0.03f : 0.8f;
            ScreenLight = on ? 0.10f : 0.9f;
            Frost = 0f;
            rime = 0f;
            if (self != null) self.Visible = on;
            Hands(!on);
            if (legs != null) legs.LeaveChair(on, home - ahead * 0.08f, 0f);
        }
        if (self != null) self.Visible = false;

        // ---- nothing is wrong. The room says so.
        yield return Black(1.5f, t => { if (At(0.4f)) Sound(OfficeAudio.Groan(1), 0.16f, 1.2f); });
        Sit();
        World(0.25f, 1f);
        if (experiment.Screen != null) experiment.Screen.Log("CONTROL ROOM:  21 °C", TerminalScreen.White);
        const float Creeps = 2.2f;
        var corner = way.frame + Vector3.up * 1.7f;
        yield return Shot(8.2f, (t, u) =>
        {
            level = Smooth(0f, 0.6f, t);
            RoomLight = 0.80f - 0.12f * u;
            ScreenLight = 0.9f;
            unsteady = 0.8f + 0.7f * Smooth(3f, 8f, t);
            if (At(0.6f)) { Write("CONTROL ROOM:  21 °C", 3f); Sound(AnomalyAudio.Click(), 0.25f); }
            // It comes in from the corners, and creaks.
            Frost = 0.42f * Smooth(Creeps, 9f, t);
            foreach (float c in new[] { 3.0f, 4.7f, 6.9f }) if (At(c)) Sound(corner, EndingAudio.Crack((int)c), 0.10f, 1.9f, 12f);
            if (t > 1.6f) Steams(2.1f, Smooth(1.5f, 4.5f, t), 0.18f);
            Look(t < 2.7f ? Monitor : t < 5.6f ? corner : Monitor + Vector3.down * 0.35f, 1.2f);
            rime = 0.25f * Smooth(4f, 8f, t);
        });

        // ---- so does the camera that sees heat. Somebody is sitting there; that is all there is. But the floor has been warmed.
        Heat(true);
        Camera00(hung, home + Vector3.up * 0.55f, Vector3.Lerp(first, behind, 0.3f), "CAM 00   HEAT\nCONTROL ROOM:  21 °C\nOPERATOR:  36 °C");
        warmth = true;
        yield return Shot(6.2f, (t, u) =>
        {
            level = 1f;
            if (At(0f)) { tear = 0.8f; Under(AnomalyAudio.Hum(), 0.10f); Sound(AnomalyAudio.Static(), 0.18f); }
            float living = Mathf.Lerp(1f, 0.62f, Smooth(1f, 6f, t));
            warm.intensity = 6f * living;
            warmer.intensity = 4f * living;
            Left_(0, t - 1.2f);
            Left_(1, t - 3.0f);
            Left_(2, t - 4.8f);
            if (At(3.4f)) Label("CAM 00   HEAT\nCONTROL ROOM:  21 °C\nOPERATOR:  34 °C");
        });

        // ---- they look round, and there is nobody. They have hands that they can hardly feel.
        Clear();
        Heat(false);
        NoSteps();
        Sit();
        var right = Vector3.Cross(Vector3.up, ahead);
        yield return Shot(9.4f, (t, u) =>
        {
            Under(null, 0f);
            RoomLight = 0.66f - 0.10f * u;
            ScreenLight = 0.7f;
            Frost = 0.42f + 0.24f * u;
            unsteady = 1.8f;
            rime = 0.25f + 0.50f * Smooth(0f, 8f, t);
            heartRate = 64f - 8f * u;
            heartVolume = 0.26f;
            blur = 0.10f * u;
            bool blows = t > 3.7f;
            if (!blows) Steams(1.7f, 1f, 0.22f);
            // Both hands before the mouth, hollow, and into them all the warmth that there is.
            if (hands != null)
            {
                hands.Shown = t > 3.1f;
                hands.AtWrist = true;
                hands.Tremble = 1f;
                hands.Lies = hands.LiesLeft = Cups_;
                float near = 0.02f * Mathf.Sin(t * 5.2f) * Smooth(5.4f, 5.8f, t);
                Vector3 At_(float side) => eye + Quaternion.Euler(0f, yaw, 0f) * new Vector3(side * (0.062f + 0.004f * Mathf.Sin(t * 5.2f)), -0.285f + side * near, 0.250f);
                var level_ = Quaternion.Euler(0f, yaw, 0f);
                hands.Given = (At_(1f), level_ * new Vector3(-0.22f, 0.92f, 0.20f), level_ * new Vector3(0.86f, 0.10f, 0.44f));
                hands.GivenLeft = (At_(-1f), level_ * new Vector3(0.22f, 0.92f, 0.20f), level_ * new Vector3(-0.86f, 0.10f, 0.44f));
            }
            if (At(4.6f) || At(7.0f))
            {
                Sound(EndingAudio.Breath(false, 1), 0.42f, 0.70f);
                for (int i = 0; i < 9; i++) Puff(eye + Quaternion.Euler(0f, yaw, 0f) * new Vector3(Random.Range(-0.03f, 0.03f), -0.12f, 0.16f + 0.01f * i), Quaternion.Euler(0f, yaw, 0f) * new Vector3(Random.Range(-0.10f, 0.10f), 0.10f, 0.26f), 0.10f + 0.012f * i, 1.0f + 0.12f * i, new Color(0.80f, 0.88f, 1f, 0.36f));
            }
            if (At(6.0f)) Sound(EndingAudio.Breath(true, 0), 0.3f, 0.8f);
            var hollow = eye + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, -0.12f, 0.27f);
            Look(t < 1.5f ? way.frame + Vector3.up * 0.9f : t < 3.0f ? behind + Vector3.up * 0.1f : hollow, t < 3f ? 0.9f : 1.0f);
        });
        if (hands != null) hands.Release();

        // ---- it is behind the chair. It has been there for a while: there are two of them now, one over the other.
        Heat(true);
        Camera00(hung, home + Vector3.up * 0.55f, Vector3.Lerp(first, behind, 0.8f), "CAM 00   HEAT\nCONTROL ROOM:  21 °C\nOPERATOR:  29 °C");
        warmth = true;
        breathRate = heartRate = 0f;
        yield return Shot(5.0f, (t, u) =>
        {
            level = 1f;
            if (At(0f)) { tear = 0.8f; Under(AnomalyAudio.Hum(), 0.10f); Sound(AnomalyAudio.Static(), 0.18f); }
            // It goes out of them, and into the floor behind them.
            float living = Mathf.Lerp(0.34f, 0.10f, Smooth(0.4f, 4.6f, t));
            warm.intensity = 6f * living;
            warmer.intensity = 4f * living;
            Left_(1, t + 3f);
            Left_(2, t + 1.2f);
            if (steps[3] != null) { steps[3].Strength = Smooth(0.3f, 3.6f, t); steps[3].Colours(Color.white * 0.95f, Color.white * Mathf.Lerp(0.10f, 0.34f, u)); }
            if (At(2.4f)) Label("CAM 00   HEAT\nCONTROL ROOM:  21 °C\nOPERATOR:  27 °C");
        });
        Clear();
        Under(null, 0f);
        Heat(false);
        NoSteps();
        warm.enabled = warmer.enabled = false;

        // ---- the lamps give out, one after the other.
        Sit();
        LookNow(Monitor + Vector3.down * 0.2f);
        yield return Shot(3.4f, (t, u) =>
        {
            unsteady = 1.8f;
            Frost = 0.80f;
            rime = 0.82f;
            blur = 0.12f;
            RoomLight = t < 0.9f ? 0.5f : t < 1.7f ? 0.24f : t < 2.5f ? 0.10f : 0.03f;
            ScreenLight = t < 1.7f ? 0.6f : 0.0f;
            if (At(0.9f)) Sound(way.frame + Vector3.up * 2.2f, OfficeAudio.LampPop(), 0.5f, 0.9f);
            if (At(1.7f)) { Sound(Monitor, EndingAudio.PowerDown(), 0.32f, 1.1f); PowerCut(); World(0f, 2f); }
            if (At(2.5f)) Sound(seat + Vector3.up * 1.0f, OfficeAudio.LampPop(), 0.55f, 0.8f);
            Look(t < 1.6f ? Monitor + Vector3.down * 0.2f : place + Vector3.up * 0.2f, 1.1f);
            Steams(1.9f, 0.8f, 0.24f);
        });

        // ---- the floor is white. But for one place.
        statue.Shown = true;
        statue.Stand(place, facing);
        statue.Hold("Pose14");
        Thaw(place + Vector3.up * 0.02f, new Vector3(0.24f, 0.30f, 0.24f));
        // Open arms are something that anybody knows.
        void Opens(float ahead_, float wide, float high)
        {
            foreach (bool r in new[] { true, false })
            {
                // It looks along facing: its right is on that side of it.
                float s = r ? 1f : -1f;
                arms.Put(r, place + facing * ahead_ + aside * (s * wide) + Vector3.up * high, aside * s + Vector3.down * 0.5f);
            }
        }
        Opens(0.34f, 0.47f, 0.98f);
        var ember = new Color(1f, 0.40f, 0.14f);
        var veins = hot ? Covers(statue.Root, "EndingVeins") : null;
        if (veins != null) { veins.SetColor("_EdgeColor", ember * 1.5f); veins.SetColor("_RimColor", ember * 0.16f); }
        var moon = Lamp("Moon", home + Vector3.up * 2.1f - facing * 0.2f + aside * 1.1f, new Color(0.62f, 0.78f, 1f), 6.5f, 0f, Everything, place + Vector3.up * 0.5f, 95f, true);
        var glow = Lamp("Glow", place + facing * 0.45f + Vector3.up * 0.45f, hot ? ember : new Color(1f, 0.80f, 0.62f), 1.7f, 0f, Everything);
        var rim = Lamp("Rim", place - facing * 0.75f + aside * 0.55f + Vector3.up * 1.75f, new Color(0.60f, 0.78f, 1f), 3f, 0f, OnlyThem);
        float drifts = 0f;
        // It smokes with warmth.
        void Smokes(float thick)
        {
            if (Time.time < drifts) return;
            drifts = Time.time + 0.16f;
            float a = Random.Range(0f, 360f);
            var off = Quaternion.AngleAxis(a, Vector3.up) * Vector3.forward * Random.Range(0.12f, 0.24f);
            Puff(place + off + Vector3.up * Random.Range(0.02f, 1.1f), Vector3.up * 0.16f + off * 0.2f, Random.Range(0.12f, 0.26f), Random.Range(1.4f, 2.4f), new Color(0.85f, 0.90f, 1f, 0.10f * thick));
        }
        float low = floorY + 1.13f;
        yield return Shot(8.6f, (t, u) =>
        {
            Frost = 0.97f;
            rime = 0.92f;
            RoomLight = 0.03f;
            ScreenLight = 0f;
            blur = 0.10f;
            unsteady = 1.5f;
            tunnel = 0.10f;
            moon.intensity = 7.5f * Smooth(0.2f, 1.8f, t);
            rim.intensity = 2.4f * Smooth(0.2f, 1.8f, t);
            glow.intensity = (hot ? 1.3f : 0.55f) * Smooth(0.5f, 2.6f, t);
            if (veins != null) veins.SetFloat("_Amount", 0.36f + 0.04f * Mathf.Sin(t * 1.7f));
            Smokes(1f);
            Steams(2.0f, 0.8f, 0.24f);
            heartRate = 52f - 6f * u;
            heartVolume = 0.36f;
            // Out of the chair, down, and over the ice to it.
            float down = Smooth(1.9f, 3.4f, t), goes = 0.55f * Smooth(3.2f, 4.5f, t) + 0.45f * Smooth(4.9f, 6.4f, t);
            var from = seat;
            var to = knees + Vector3.up * 1.13f;
            eye = Vector3.Lerp(from, to, goes) + Vector3.up * (Mathf.Lerp(seat.y, low, down) - Mathf.Lerp(from.y, to.y, goes)) + Vector3.up * (0.035f * Mathf.Sin(goes * Mathf.PI * 4f));
            Roll(5f * Mathf.Sin(goes * Mathf.PI * 2f), 0.5f);
            if (At(2.0f)) Sound(OfficeAudio.Scrape(1), 0.16f, 1.2f);
            if (At(2.9f)) Sound(EndingAudio.Fall(), 0.24f, 1.3f);
            foreach (float s in new[] { 3.7f, 4.3f, 5.3f, 6.0f }) if (At(s)) Sound(eye + Vector3.down * 0.9f, EndingAudio.Crack((int)(s * 3f)), 0.09f, 2.2f, 8f);
            // Its feet, in a place where there is no ice. Then the rest of it.
            var feet_ = place + Vector3.up * 0.06f + facing * 0.12f;
            Look(t < 4.4f ? feet_ : Vector3.Lerp(feet_, place + Vector3.up * 0.95f, Smooth(4.4f, 6.6f, t)), 0.9f);
            Zoom(BaseFov - 8f * Smooth(1f, 3f, t) + 8f * Smooth(4.4f, 6f, t), 1f);
        });

        // ---- both hands on it. It is warm.
        var skin = place + facing * Front;
        yield return Shot(8.6f, (t, u) =>
        {
            Smokes(0.8f);
            moon.intensity = 7.5f - 3f * u;
            glow.intensity = (hot ? 1.3f : 0.55f) + 0.5f * Smooth(1f, 4f, t);
            if (veins != null) veins.SetFloat("_Amount", 0.36f + 0.10f * u);
            unsteady = 1.4f - 0.9f * u;
            blur = 0.10f * (1f - u);
            tunnel = 0.10f + 0.12f * u;
            heartRate = 46f - 4f * u;
            heartVolume = 0.40f;
            rime = 0.92f;
            // The ice goes off their fingers, and runs.
            thawed = 0.55f * Smooth(1.5f, 5.0f, t);
            if (hot) burnt = 0.62f * Smooth(2.0f, 7.5f, t);
            if (hands != null)
            {
                hands.Shown = true;
                hands.AtWrist = true;
                hands.Lag = 0.10f;
                hands.Tremble = 1f - 0.9f * Smooth(1.2f, 3.5f, t);
                hands.Lies = hands.LiesLeft = Presses_;
                float lays = Goes(0.1f, 1.45f, t);
                (Vector3, Vector3, Vector3) Lays(float s)
                {
                    var wrist = skin + aside * (-0.105f * s) + Vector3.up * 0.93f + facing * 0.038f;
                    var from = eye - facing * 0.22f + aside * (-0.13f * s) + Vector3.down * 0.42f;
                    return (Vector3.Lerp(from, wrist, lays), (Vector3.up + aside * (0.12f * s)).normalized, facing);
                }
                (hands.Given, hands.GivenLeft) = (Lays(1f), Lays(-1f));
            }
            if (At(1.5f)) { Sound(skin + Vector3.up, AnomalyAudio.Sizzle(), hot ? 0.5f : 0.10f, hot ? 0.8f : 0.6f, 6f); Sound(EndingAudio.Breath(true, 1), 0.4f, 0.75f); }
            if (hot && At(3.8f)) Sound(skin + Vector3.up, AnomalyAudio.Sizzle(), 0.4f, 0.7f, 6f);
            // Nobody has ever let out a breath like that.
            if (At(2.9f)) Sound(EndingAudio.Breath(false, 2), 0.5f, 0.55f);
            if (At(5.2f)) Sound(EndingAudio.Breath(true, 2), 0.24f, 0.6f);
            if (At(7.2f)) Sound(EndingAudio.Breath(false, 2), 0.24f, 0.5f);
            Look(t < 3.9f ? skin + Vector3.up * 1.06f : statue.Head, t < 3.9f ? 0.8f : 1.3f);
            // They look up at it, and blink. It has not moved. Its arms are not where they were.
            if (At(5.1f)) Blink(() => Opens(0.52f, 0.31f, 1.03f), 0.12f);
            if (At(7.1f)) Blink(() => Opens(0.60f, 0.19f, 1.02f), 0.16f);
        });

        // ---- they lay their face against it. It is almost like somebody.
        float side = 1f;
        var cheek = place + facing * (Front + 0.105f) + aside * (0.03f * side) + Vector3.up * 1.12f;
        yield return Shot(8.2f, (t, u) =>
        {
            Smokes(0.6f);
            if (hands != null) hands.Shown = false;
            moon.intensity = 4.5f;
            glow.intensity = (hot ? 1.8f : 1.05f);
            unsteady = 0.4f * (1f - u);
            Move(cheek, 1.6f);
            // Along its chest, and over the arm that lies round them.
            Look(cheek + aside * side - facing * 0.10f + Vector3.down * 0.36f, 1.3f);
            Roll(-13f * side * Smooth(0.4f, 2f, t), 1.2f);
            if (At(0.5f)) Blink(() => Opens(0.50f, 0.07f, 0.96f), 0.12f);
            heartRate = t < 6.6f ? Mathf.Lerp(38f, 20f, u) : 0f;
            heartVolume = 0.5f;
            if (At(1.2f)) Sound(EndingAudio.Breath(true, 2), 0.18f, 0.55f);
            if (At(3.4f)) Sound(EndingAudio.Breath(false, 2), 0.18f, 0.48f);
            Muffle(0.6f * Smooth(2f, 7f, t));
            fade = 0.35f * u;
            tunnel = 0.22f + 0.4f * Smooth(3f, 8f, t);
            // As one falls asleep: down, a little up again, and down.
            lids = 0.55f * Smooth(1.6f, 3.2f, t) - 0.22f * Smooth(3.4f, 4.2f, t) + 0.67f * Smooth(4.6f, 6.8f, t);
        });
        yield return Black(3.0f, t =>
        {
            if (At(0f)) { heartRate = 0f; Muffle(0.75f); }
            if (At(0.5f)) Beat(0.42f, 0.7f);
            if (At(2.0f)) Beat(0.26f, 0.6f);
        });

        // ---- it is the same room. There never was any ice in it.
        moon.enabled = glow.enabled = rim.enabled = false;
        if (veins != null) veins.SetFloat("_Amount", 0f);
        Muffle(0f);
        Frost = rime = thawed = burnt = 0f;
        RoomLight = 0.62f;
        ScreenLight = 0.7f;
        ScreenOut = false;
        Controls(0.22f);
        Hands(false);
        Opens(0.46f, 0.045f, 0.96f);
        if (legs != null) legs.LeaveChair(true, home + facing * 0.30f - aside * (side * 0.45f), 35f);
        Material ice = null;
        if (self != null)
        {
            self.Visible = true;
            var on = place + facing * (Front + 0.245f) + Vector3.up * 0.47f;
            var rests = place + facing * (Front + 0.115f) + Vector3.up * 1.13f;
            self.transform.SetPositionAndRotation(Vector3.ProjectOnPlane(on, Vector3.up) + Vector3.up * floorY, Quaternion.LookRotation(-facing));
            limbs.Kneels(on, -facing, rests, 1f);
            foreach (bool r in new[] { true, false })
            {
                // They look the other way: their right is its left.
                float s = r ? -1f : 1f;
                limbs.Reach(r, place - facing * (Front - 0.02f) + aside * (s * 0.03f) + Vector3.up * (r ? 1.02f : 0.90f), -aside * s, facing, 1f);
            }
            ice = Covers(self.transform, "EndingRime");
            if (ice != null) ice.SetFloat("_Amount", 0.74f);
        }
        // What has come off them lies round their knees.
        var round = Marks(Patch_, Left.Rime, place + facing * 0.45f, Vector3.down, facing, new Vector3(1.6f, 1.6f, 0.14f), new Color(0.30f, 0.34f, 0.38f, 0.8f), Color.white);
        var both = place + facing * 0.25f + Vector3.up * 0.75f;
        var from_ = Overlook(both, (facing * 0.22f + aside * side).normalized, 1.4f, 2.6f);
        night.enabled = true;
        night.transform.position = from_;
        night.transform.rotation = Quaternion.LookRotation(both - from_);
        night.intensity = 2.0f;
        var it = Lamp("It", place + facing * 0.7f + aside * 1.0f + Vector3.up * 1.2f, Color.white, 3.2f, 0f, OnlyIt);
        var it2 = Lamp("ItToo", place - facing * 0.7f + aside * 0.8f + Vector3.up * 1.1f, Color.white, 3.2f, 0f, OnlyIt);
        const float Turns = 5.6f;
        Camera00(from_, both, "CAM 00   CONTROL ROOM\n+06:00:00\nCONTROL ROOM:  21 °C", 44f);
        yield return Shot(Turns + 5.0f, (t, u) =>
        {
            level = 1f;
            if (At(0f)) Under(AnomalyAudio.Hum(), 0.10f);
            if (At(Turns))
            {
                // And by the other kind of light there is one living thing in it.
                Sound(OfficeAudio.Switch(), 0.7f, 0.9f);
                Sound(AnomalyAudio.Static(), 0.25f);
                tear = 1f;
                warmth = true;
                night.intensity = 0.07f;
                RoomLight = 0.02f;
                ScreenLight = 0.05f;
                Glows();
                if (round != null) round.Strength = 0f;
                if (ice != null) ice.SetFloat("_Amount", 0f);
                it.intensity = 8f;
                it2.intensity = 5f;
                Label("CAM 00   HEAT\nCONTROL ROOM:  21 °C\nOPERATOR:  21 °C\nSCP-650:  37 °C");
            }
            // As warm things are, it isn't quite still.
            if (t > Turns) { float beats = 1f + 0.05f * Mathf.Sin(t * 2.2f); it.intensity = 8f * beats; it2.intensity = 5f * beats; }
            if (t > Turns + 4.8f) level = 0f;
        });
        night.enabled = it.enabled = it2.enabled = false;
    }

    /// <summary>For the camera that sees heat: as pale as warm things are to it, so that its lamps make all of it out. It stays so.</summary>
    void Glows()
    {
        foreach (var r in statue.Root.GetComponentsInChildren<Renderer>())
            foreach (var m in r.materials)
            {
                if (!m.HasProperty("_BaseMap")) continue;
                m.SetTexture("_BaseMap", null);
                m.SetTexture("_MetallicGlossMap", null);
                m.DisableKeyword("_METALLICSPECGLOSSMAP");
                m.SetColor("_BaseColor", Color.white * 0.9f);
                m.SetFloat("_Metallic", 0f);
                m.SetFloat("_Smoothness", 0.1f);
            }
    }

    /// <summary>From the middle of it to the front of its chest (metres).</summary>
    const float Front = 0.115f;

    /// <summary>Hollow, as for water, or for one's own breath.</summary>
    static readonly float[] Cups_ = { 6, 14, 10, /**/ 24, 26, 14, /**/ 25, 27, 15, /**/ 26, 28, 16, /**/ 28, 30, 17, /**/ 10, /**/ 1, 0, -1, -2 };

    /// <summary>A place on the floor so far from another, with that much room round it; rather behind the chair than beside the desk.</summary>
    Vector3 Clearest(Vector3 from, float near, float far, float round)
    {
        var best = from - ahead * near;
        float least = float.MaxValue;
        for (int i = -5; i <= 5; i++)
            for (float d = near; d <= far; d += 0.15f)
            {
                var wanted = from + Quaternion.AngleAxis(i * 22f, Vector3.up) * -ahead * d;
                var at = Floor(wanted, 0.4f);
                at.y = floorY;
                float cost = (at - wanted).magnitude * 2f + (d - near) * 0.5f + Mathf.Abs(i) * 0.03f;
                if (legs != null && legs.Near(at, 0.12f) == null) cost += 8f;
                if (Physics.CheckCapsule(at + Vector3.up * (round + 0.05f), at + Vector3.up * 1.5f, round, ~0, QueryTriggerInteraction.Ignore)) cost += 1.2f;
                if (Physics.CheckCapsule(at + Vector3.up * 0.45f, at + Vector3.up * 1.5f, 0.38f, ~0, QueryTriggerInteraction.Ignore)) cost += 3f;
                if (cost < least) { least = cost; best = at; }
            }
        return best;
    }

    /// <summary>A place for the room's camera, up on that side of something, from which nothing stands before it.</summary>
    Vector3 Overlook(Vector3 what, Vector3 from, float near, float far)
    {
        var best = Corner(what, what);
        float most = float.MinValue;
        for (int i = -8; i <= 8; i++)
            for (float d = near; d <= far; d += 0.2f)
                foreach (float under in new[] { 0.25f, 0.6f })
                {
                    var way = Quaternion.AngleAxis(i * 15f, Vector3.up) * from;
                    var at = new Vector3(what.x, ceilingY - under, what.z) + way * d;
                    if (!office.Inside(new Vector2(at.x, at.z), 0.18f) || Physics.CheckSphere(at, 0.12f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    float score = Mathf.Min(d, 2.6f) - Mathf.Abs(i) * 0.09f + under * 0.8f;
                    foreach (var off in new[] { Vector3.zero, Vector3.up * 0.55f, Vector3.down * 0.45f, Vector3.Cross(Vector3.up, way) * 0.35f, Vector3.Cross(way, Vector3.up) * 0.35f })
                    {
                        var to = what + off - at;
                        if (Cast(at, to.normalized, to.magnitude - 0.25f, out _)) score -= 0.9f;
                    }
                    if (score > most) { most = score; best = at; }
                }
        return best;
    }
}
