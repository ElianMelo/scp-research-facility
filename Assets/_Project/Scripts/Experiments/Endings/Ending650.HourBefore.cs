using System.Collections;
using UnityEngine;

/// <summary>
/// SCP-650 out of the radiological chamber. Its test log has it take up every wavelength there is and give it back later, to whoever
/// is nearest; and once an operator's badge showed the dose of a test an hour before it was made. So this one goes the wrong way round.
/// The operator is in their chair, their badge is black, and the desk has the dose on file, with a time of exposure that is still to
/// come. Then what it does to a body: the skin red, blistered, dead, the sickness, the blood; and all the while it is still on the
/// monitor, in its beam, until it isn't. It is nearer at every blink. When there is a wall behind them and it is before them, with an
/// arm on either side, the count runs out, and it gives everything back at once. What is left of them is on that wall: where they stood
/// the paint has kept its colour. It had been there for an hour.
/// (Game additions: that what it gives can come before what it takes, and the mark.)
/// </summary>
public sealed partial class Ending650
{
    IEnumerator HourBefore()
    {
        var home = Vector3.ProjectOnPlane(seat, Vector3.up) + Vector3.up * floorY;
        statue = Actor(Everything | OnlyIt);
        var arms = StatueArms.On(statue);
        statue.Shown = false;
        yield return Black(0.1f);

        // The wall that they will have behind them: bare, with floor before it, and it comes in at the door that is further off.
        foreach (var c in Physics.OverlapSphere(home + Vector3.up, 5f, ~0, QueryTriggerInteraction.Ignore))
            if (c.name.StartsWith("Extinguisher") || c.name.StartsWith("WallClock")) c.gameObject.SetActive(false);
        var (foot, out_) = BareWall(0.92f, 1.95f, (at, away) =>
        {
            var before = at + away * 0.45f;
            float cost = legs != null && legs.Near(before, 0.16f) == null ? 9f : 0f;
            float far = Off(before, home, home);
            cost += Mathf.Max(0f, 1.0f - far) * 3f + Mathf.Max(0f, far - 2.4f) * 0.8f;
            // Rather not one that they have before them all the time.
            return cost + Mathf.Max(0f, Vector3.Dot((before - home).normalized, ahead)) * 1.5f;
        });
        var across = Vector3.Cross(Vector3.up, out_);
        var way = default(Way);
        foreach (var w in Ways()) if (way.door == null || (w.frame - foot).sqrMagnitude > (way.frame - foot).sqrMagnitude) way = w;
        MakeWay(at => Mathf.Min(Off(at, foot + out_ * 0.6f, home) - 0.05f, Off(at, foot, foot + out_ * 1.6f) - 0.25f));
        var mark = Marks(Stood_, Left.Burnt, foot + Vector3.up * (StoodHigh * 0.5f - 0.08f), -out_, Vector3.up, new Vector3(StoodWide, StoodHigh, 0.5f), new Color(0.13f, 0.115f, 0.10f), new Color(1.72f, 1.62f, 1.42f));
        if (mark != null) mark.Strength = 0f;

        // How it gets there from the door, a blink at a time.
        var stands = foot + out_ * 0.61f;
        var line = Vector3.ProjectOnPlane(way.In(0.1f) - (foot + out_ * 0.75f), Vector3.up);
        Vector3 Nearer(float k) { var at = Floor(foot + out_ * 0.75f + line * k, 0.4f); at.y = floorY; return at; }

        // The count, and what it does to them before it has happened. All of it goes by one clock.
        const float Whole_ = 30f;
        float zero = 0f, ticks = 0f;
        float Until() => zero - Time.time;
        void Says_(int seconds, float shown) => Write(Loc.F("TIME OF EXPOSURE:  IN {0} SECONDS", seconds), shown);
        void Counter(float much)
        {
            // Not even: each by itself, as they come.
            if (Time.time < ticks) return;
            ticks = Time.time + Mathf.Max(0.012f, -Mathf.Log(Mathf.Max(0.02f, Random.value)) / Mathf.Max(0.5f, much));
            Sound(Monitor + Vector3.down * 0.3f, AnomalyAudio.Tick(), 0.30f, Random.Range(0.96f, 1.05f), 9f);
        }
        void Retch(int n) => Sound(SoundBank.Take("Choke", n) ?? EndingAudio.Breath(true, n % 3), 0.55f, 0.9f);

        yield return Black(1.4f, t => { if (At(0.8f)) Sound(Monitor + Vector3.down * 0.3f, AnomalyAudio.Tick(), 0.3f, 1f, 9f); });

        // ---- the desk knows it already.
        Sit();
        World(0.35f, 1f);
        zero = Time.time + Whole_ + 0.9f;
        InChamber = true;
        if (experiment.Screen != null)
        {
            // The picture of it, and nothing across that.
            experiment.Screen.Alert(null);
            experiment.Screen.ClearLog();
            experiment.Screen.Log("DOSE RECORDED:  9.4 SIEVERT", TerminalScreen.Red);
            experiment.Screen.Log("TIME OF EXPOSURE:  NOT YET", TerminalScreen.Red);
        }
        // As long as they look at it, it stays as it is, on a monitor too.
        if (motion != null) motion.enabled = false;
        // It stands in its beam, or nobody would know it in there; and the beam stays on when it doesn't.
        var (spot, _, toLens, _) = Chamber();
        var hue = experiment is RadiologicalExperiment source ? Color.Lerp(source.BeamColor, Color.white, 0.30f) : new Color(0.8f, 1f, 0.6f);
        var beam = Lamp("Beam", spot + Vector3.up * 2.9f - toLens * 0.35f, hue, 5.5f, 46f, Everything | OnlyIt | 1u << 5, spot, 34f, true);
        var edges = Lamp("Edges", spot + Vector3.up * 1.7f + toLens * 1.1f + Vector3.Cross(Vector3.up, toLens) * 0.9f, hue, 3.4f, 5f, 1u << 5);
        yield return Shot(6.0f, (t, u) =>
        {
            level = Smooth(0f, 0.5f, t);
            RoomLight = 0.85f;
            ScreenLight = 1f;
            unsteady = 1f;
            if (At(0.5f)) { Write("DOSE RECORDED:  9.4 SIEVERT", 2.0f); Sound(AnomalyAudio.Click(), 0.25f); }
            if (At(2.7f)) { Says_(Mathf.RoundToInt(Until()), 2.6f); Sound(AnomalyAudio.Click(), 0.25f); }
            if (t > 1.2f) Counter(3f + 5f * u);
            Look(Monitor + (t < 3.4f ? Vector3.down * 0.05f : Vector3.up * 0.08f), 0.9f);
            Zoom(BaseFov - 20f * Smooth(0.4f, 3f, t), 1.4f);
            if (At(3.6f)) { breathRate = 16f; breathVolume = 0.14f; }
        });

        // ---- their own hands.
        yield return Shot(7.2f, (t, u) =>
        {
            RoomLight = 0.85f;
            unsteady = 1.2f;
            Zoom(BaseFov, 0.8f);
            Counter(9f + 16f * u);
            breathRate = 18f + 10f * u;
            breathVolume = 0.18f + 0.10f * u;
            heartRate = 88f + 22f * u;
            heartVolume = 0.30f;
            // The skin goes red as one looks at it, and then it lifts.
            burnt = 0.05f + 0.40f * Smooth(0.6f, 6.6f, t);
            Turned(Goes(0f, 1.0f, t), t);
            Look(seat + Quaternion.LookRotation(ahead) * new Vector3(0f, -0.27f, 0.40f), 0.8f);
            if (At(4.3f)) Sound(EndingAudio.Breath(true, 1), 0.42f, 1.1f);
            if (At(5.5f)) { Retch(0); Blow(9f, 0f, 2f); }
            blur = 0.12f * Smooth(5.4f, 6.4f, t);
        });

        // ---- it is where it belongs, in the beam. It is not.
        yield return Shot(5.4f, (t, u) =>
        {
            unsteady = 1.7f;
            Counter(24f + 14f * u);
            breathRate = 28f;
            breathVolume = 0.26f;
            heartRate = 112f;
            heartVolume = 0.36f;
            burnt = 0.45f + 0.10f * u;
            blood = 0.16f * Smooth(1.5f, 5f, t);
            blur = 0.12f * (1f - Smooth(0.2f, 1f, t)) + 0.14f * Smooth(3.4f, 4.2f, t);
            if (hands != null) hands.Shown = t < 0.25f;
            if (At(1.4f)) Blink(() => { InChamber = false; statue.Shown = true; statue.Stand(way.In(-0.02f), Vector3.ProjectOnPlane(seat - way.frame, Vector3.up)); statue.Hold("Pose08"); }, 0.10f);
            if (At(3.3f)) { Retch(1); Blow(11f, -3f, -3f); }
            Zoom(BaseFov - (t < 2.6f ? 20f : 0f), 0.7f);
            Look(t < 2.7f ? Monitor + Vector3.up * 0.08f : way.frame + Vector3.up * 1.25f, 0.8f);
            if (At(2.6f)) Says_(Mathf.RoundToInt(Until()), 2.2f);
        });

        // ---- up, and away from it, with their eyes on it, which is all that was ever asked of them.
        var up = seat + Vector3.up * 0.14f;
        var back = foot + out_ * 0.17f + Vector3.up * 1.50f;
        var lit = Lamp("Before", foot + out_ * 1.5f + across * 0.9f + Vector3.up * 2.0f, new Color(0.90f, 0.95f, 1f), 4f, 0f, OnlyThem, foot + out_ * 0.5f + Vector3.up * 1.2f, 80f);
        const float Goes_ = 7.0f, Hits = 4.7f;
        yield return Shot(Goes_, (t, u) =>
        {
            unsteady = 2f;
            RoomLight = 0.85f - 0.30f * u;
            Counter(40f + 30f * u);
            breathRate = 32f;
            breathVolume = 0.30f;
            heartRate = 122f + 22f * u;
            heartVolume = 0.45f;
            burnt = 0.55f + 0.35f * u;
            blood = 0.16f + 0.16f * u;
            blur = 0.10f + 0.06f * u;
            tunnel = 0.10f + 0.10f * u;
            lit.intensity = 2.2f * Smooth(3f, 6f, t);
            float rises = Smooth(0.1f, 1.0f, t), goes = Goes(0.8f, Hits, t);
            eye = Vector3.Lerp(Vector3.Lerp(seat, up, rises), back, goes) + Vector3.up * (0.018f * Mathf.Sin(t * 7.5f) * Mathf.Sin(goes * Mathf.PI));
            if (At(0.2f)) Sound(OfficeAudio.Scrape(2), 0.24f, 1.3f);
            for (int i = 0; i < 6; i++) if (At(1.2f + i * 0.58f)) Sound(eye + Vector3.down * 1.4f, OfficeAudio.Step(0, i), 0.30f, 1.05f, 9f);
            if (At(Hits - 0.12f)) { Sound(back, AnomalyAudio.Thud(1), 0.6f, 1.1f, 9f); Blow(-4f, 0f, 1.5f); }
            Look(statue.Head, 0.45f);
            if (At(1.5f)) Blink(() => Comes(Nearer(0.72f), "Pose13"), 0.09f);
            if (At(3.1f)) { Retch(2); Blow(10f, 4f, 3f); }
            if (At(3.25f)) Blink(() => Comes(Nearer(0.42f), "Pose04"), 0.12f);
            if (At(4.9f)) Blink(() => Comes(Nearer(0.17f), "Pose02"), 0.09f);
            if (At(5.3f)) Says_(Mathf.Max(3, Mathf.RoundToInt(Until())), 1.8f);
            Shields(Smooth(2.2f, 3.2f, t), 0.34f, 0.17f);
        });
        void Comes(Vector3 at, string pose)
        {
            statue.Shown = true;
            statue.Stand(at, foot + out_ * 0.2f - at);
            statue.Hold(pose);
        }

        // ---- nothing between them and it. It has a hand's place on the wall on either side of their head, and no hands.
        var veins = Covers(statue.Root, "EndingVeins");
        var colour = experiment is RadiologicalExperiment rays ? Color.Lerp(rays.BeamColor, Color.white, 0.35f) : new Color(1f, 0.92f, 0.75f);
        colour /= Mathf.Max(0.2f, colour.maxColorComponent);
        if (veins != null) { veins.SetColor("_EdgeColor", colour * 2.6f); veins.SetColor("_RimColor", colour * 0.5f); }
        var gives = Lamp("Gives", stands + Vector3.up * 1.02f - out_ * 0.30f, colour, 5f, 0f, Everything);
        int counted = 99;
        yield return Shot(Mathf.Max(2.6f, Until() - 0.12f), (t, u) =>
        {
            if (At(0f)) Blink(() =>
            {
                Comes(stands, "Pose14");
                foreach (bool r in new[] { true, false }) arms.Put(r, foot + across * (r ? -0.30f : 0.30f) + out_ * 0.045f + Vector3.up * 1.43f, across * (r ? -1f : 1f) + Vector3.up * 0.3f);
            }, 0.12f);
            // The counter has stopped. There is a point where it has nothing more to say.
            if (At(0.20f)) { World(0f, 20f); Under(EndingAudio.Ring(), 0.07f); }
            unsteady = 1.6f;
            RoomLight = 0.55f - 0.35f * u;
            lit.intensity = 2.2f * (1f - 0.6f * u);
            breathRate = 0f;
            if (At(0.35f)) Sound(EndingAudio.Breath(true, 0), 0.4f, 1.2f);
            heartRate = 150f;
            heartVolume = 0.55f;
            burnt = 0.92f + 0.08f * u;
            blood = 0.34f;
            tunnel = 0.18f;
            int left = Mathf.CeilToInt(Until());
            if (t > 0.4f && left != counted && left >= 1 && left <= 5) { counted = left; Sound(AnomalyAudio.Click(), 0.45f, 0.8f); }
            // It comes up in it from the inside, along everything that ever cracked.
            if (veins != null) veins.SetFloat("_Amount", 0.50f * Smooth(0.8f, 1f, u * 1.0f) + 0.22f * Smooth(0.25f, 0.9f, u));
            gives.intensity = 0.55f * Smooth(0.3f, 1f, u);
            Look(statue.Head + Vector3.down * 0.04f, 0.35f);
            // Down, flat to the wall; and at the last up again, before their eyes.
            float shields = u > 0.5f ? Smooth(0.72f, 0.95f, u) : 1f - Smooth(0.15f, 0.5f, t);
            Shields(shields, Mathf.Lerp(0.34f, 0.205f, Smooth(0.4f, 0.6f, u)), Mathf.Lerp(0.17f, 0.068f, Smooth(0.4f, 0.6f, u)));
        });

        // ---- the eyes are shut, and both hands before them, and it makes no difference.
        bool calm = GameSettings.CalmLights.On;
        var behind_ = new GameObject("Light").transform;
        behind_.SetParent(stage, false);
        behind_.position = eye + out_ * 0.29f + Vector3.down * 0.01f;
        var halo = EndingProps.Halo(behind_, Vector3.zero, 1.5f, Color.black);
        const float Shines = 2.7f;
        yield return Shot(Shines, (t, u) =>
        {
            float goes = calm ? Smooth(0f, 0.9f, t) : Smooth(0f, 0.10f, t), strong = calm ? 0.45f : 1f;
            if (At(0f)) { heartRate = 0f; Under(null, 0f); Sound(EndingAudio.Ring(), 0.5f); Sound(AnomalyAudio.Rumble(), 0.55f, 0.6f); }
            unsteady = 0.6f;
            RoomLight = 0.2f;
            blood = 0.20f;
            tunnel = 0.10f;
            shone = goes;
            // As light looks through shut lids: red, then no colour at all.
            var through_ = Color.Lerp(new Color(1f, 0.30f, 0.10f), new Color(1f, 0.80f, 0.55f), Smooth(0.5f, 2.2f, t));
            if (halo != null) halo.material.SetColor("_Color", through_ * (goes * strong * Mathf.Lerp(1.6f, 3.4f, u)));
            gives.intensity = 30f * goes * strong;
            if (veins != null) veins.SetFloat("_Amount", 0.95f);
            Look(eye + out_ * 1f + Vector3.down * 0.03f, 0.3f);
            Shields(1f, 0.205f, 0.068f);
            white = strong * (0.10f * goes + 0.90f * Smooth(1.7f, Shines, t));
            if (At(0.25f)) Sound(AnomalyAudio.Sizzle(), 0.6f, 0.7f);
        });
        shone = white = 0f;
        if (halo != null) halo.enabled = false;
        gives.enabled = lit.enabled = false;
        statue.Shown = false;
        arms.Let();
        if (veins != null) veins.SetFloat("_Amount", 0f);
        if (hands != null) hands.Release();
        yield return Black(3.0f, t =>
        {
            if (At(0f)) { breathRate = 0f; blood = burnt = 0f; }
            if (At(0.9f)) Sound(EndingAudio.Fall(), 0.4f, 0.85f);
            if (At(2.3f)) Sound(Monitor + Vector3.down * 0.3f, AnomalyAudio.Tick(), 0.25f, 1f, 9f);
        });

        // ---- where they stood, the wall is as it was.
        Hands(false);
        World(0f, 5f);
        if (mark != null) mark.Strength = 1f;
        RoomLight = 0.45f;
        ScreenLight = 0.7f;
        if (legs != null) legs.LeaveChair(true, home + across * 0.2f, 60f);
        var middle = foot + Vector3.up * 1.02f;
        var lens = Overlook(middle, out_, 1.7f, 3.4f);
        var night = Lamp("Camera", lens, Color.white, 9f, 3.4f, Everything, middle, 100f, true);
        // They lie along the wall, under it, if there is floor for a man there.
        CuredBody self = null;
        foreach (float s in new[] { 1f, -1f })
        {
            var lies = foot + out_ * 0.55f + across * (0.75f * s);
            bool room_ = true;
            for (float k = -0.1f; k <= 1.5f; k += 0.2f) room_ &= !Physics.CheckSphere(lies - across * (k * s) + Vector3.up * 0.30f, 0.20f, ~0, QueryTriggerInteraction.Ignore);
            if (!room_) continue;
            self = Themselves(lies, across * s);
            if (self != null) self.Lie();
            break;
        }
        const float Back = 5.2f, Lays = 3.2f;
        // On whichever side of it there is room for them.
        float by = Physics.CheckCapsule(foot + out_ * 0.46f + across * 0.70f + Vector3.up * 0.4f, foot + out_ * 0.46f + across * 0.70f + Vector3.up * 1.5f, 0.2f, ~0, QueryTriggerInteraction.Ignore) ? -1f : 1f;
        CuredBody before_ = null;
        DeadLimbs limbs = null;
        Camera00(lens, middle, "CAM 00   CONTROL ROOM\n+00:04:00\nTIME OF EXPOSURE:  00:00:00", 58f);
        yield return Shot(Back + 7.0f, (t, u) =>
        {
            level = 1f;
            if (At(0f)) Under(AnomalyAudio.Hum(), 0.10f);
            if (At(Back))
            {
                // The same camera, an hour before the test. They have only just come in.
                tear = 1f;
                Sound(AnomalyAudio.Static(), 0.25f);
                Label("CAM 00   CONTROL ROOM\n-01:00:00\nTIME OF EXPOSURE:  NOT YET");
                RoomLight = 0.95f;
                ScreenLight = 1f;
                if (self != null) self.Visible = false;
                // Beside it, so that it is to be seen.
                before_ = Themselves(foot + out_ * 0.46f + across * (by * 0.70f), across * (-by * 0.75f) - out_);
                if (before_ != null) limbs = DeadLimbs.On(before_);
            }
            if (before_ != null && t > Back)
            {
                // They look at it for a while. Then they lay their hand on its hand. It fits.
                float k = Smooth(Back + 1.3f, Back + Lays, t);
                var fits = foot + across * (by * (StoodHand.x + 0.01f)) + Vector3.up * (StoodHand.y - 0.05f) + out_ * 0.03f;
                before_.Look(foot + Vector3.up * 1.62f, 1f);
                limbs.Reach(by > 0f, Vector3.Lerp(foot + across * (by * 0.52f) + out_ * 0.34f + Vector3.up * 1.0f, fits, k), Vector3.up, -out_, k);
            }
            if (At(Back + Lays)) Sound(EndingAudio.Breath(true, 1), 0.16f, 0.9f);
            if (t > Back + 6.7f) level = 0f;
        });
        night.enabled = false;
    }

    /// <summary>
    /// Both hands, as one looks at one's own: before them, low, the palms up and a little to each other; and then turned over, to see
    /// whether it is on the backs as well.
    /// </summary>
    void Turned(float raised, float t)
    {
        if (hands == null) return;
        hands.Shown = true;
        hands.AtWrist = true;
        hands.Tremble = 1f;
        hands.Lies = hands.LiesLeft = Slack;
        var from = Quaternion.LookRotation(ahead);
        float over = 176f * Goes(3.1f, 4.3f, t);
        (Vector3, Vector3, Vector3) One(float hand)
        {
            var fingers = new Vector3(-0.34f * hand, 0.42f, 0.78f).normalized;
            var back = Vector3.ProjectOnPlane(new Vector3(0.18f * hand, -1f, 0.45f), fingers).normalized;
            // Round by the little finger's side, as a forearm turns.
            back = Quaternion.AngleAxis(over * hand, fingers) * back;
            var at = new Vector3(0.135f * hand, Mathf.Lerp(-0.46f, -0.235f, raised), 0.265f);
            return (seat + from * at, from * fingers, from * back);
        }
        (hands.Given, hands.GivenLeft) = (One(1f), One(-1f));
    }

    /// <summary>Both hands held up against something, before the face: how far they are up, how far before the eyes and how far aside each is.</summary>
    void Shields(float raised, float before, float wide)
    {
        if (hands == null) return;
        hands.Shown = raised > 0.02f;
        hands.AtWrist = true;
        hands.Lag = 0.07f;
        hands.Tremble = 1f;
        hands.Lies = hands.LiesLeft = Spread;
        var from = Quaternion.Euler(0f, yaw, 0f);
        (Vector3, Vector3, Vector3) One(float hand) => (eye + from * new Vector3(wide * hand, Mathf.Lerp(-0.55f, -0.145f, raised), before), from * new Vector3(-0.16f * hand, 0.97f, 0.05f).normalized, from * new Vector3(0.10f * hand, 0.05f, -1f).normalized);
        (hands.Given, hands.GivenLeft) = (One(1f), One(-1f));
    }

    /// <summary>Up against something, the fingers apart and a little bent.</summary>
    static readonly float[] Spread = { -8, 12, 10, /**/ 8, 14, 8, /**/ 7, 14, 8, /**/ 9, 15, 8, /**/ 12, 17, 9, /**/ -12, /**/ 7, 1, -5, -11 };
}
