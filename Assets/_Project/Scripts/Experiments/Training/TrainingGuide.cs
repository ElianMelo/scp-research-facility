using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Goes through a training run with the player, a step at a time (TrainingRun). Each says on a card what to do and why
/// (TrainingCard), marks what it is about (TrainingMarker) and waits until it has really been done, whichever way. What a
/// step needs and has been undone (the session stopped, another profile, off the target) is asked for again first. What
/// is told at each step is one Order, made up anew every frame from how the room stands.
/// Added to the thermal room as it wakes, when TrainingRun is on.
/// </summary>
public class TrainingGuide : MonoBehaviour
{
    /// <summary>What there is to do at this moment.</summary>
    class Order
    {
        public string Do, Now, Why;
        public TrainingMark Mark;
        /// <summary>How far it has been done, 0 to 1.</summary>
        public float Far;
        public TrainingCard.Tone Tone;
    }

    class Step
    {
        public string Chapter;
        public Func<string> Why;
        public Func<Order> What;
        public Func<bool> Done;
        public Action Begin, Skip;
        /// <summary>There is only something to be looked at or read: Enter goes on.</summary>
        public bool Read;
    }

    const int Cold = 1, Neutral = 2;
    const float SkipAfter = 40f, Gather = 300f, Moved = 0.07f;
    /// <summary>The temperatures that are asked for, all of them a few notches from where the lever is then.</summary>
    const float FirstCold = -48f, FirstNeutral = 37f, NextCold = -27f;

    ThermalExperiment room;
    ContainmentInterference threat;
    CountermeasureStation station;
    OperatorInteraction operatorIs;
    RunController run;
    EndRunButton stop;
    TrainingCard card;
    TrainingMarker marker;
    readonly List<Step> steps = new List<Step>();
    int at = -1;
    float age, held, doneFor = -1f, away, first, before;
    float coldAim = FirstCold;
    bool wrote;
    Order order;
    string saidWhy;
    TrainingCard.Tone saidTone;

    // Where the eyes and the feet were, for the first steps.
    Quaternion looked;
    Vector3 stood;
    int lastIndex;
    float[] tried;
    int tests;

    TrainingMark monitor, cold, neutral, session, temperature, status, emotion, gauge, agitation, knowledge, folder, handle, end;
    TrainingMark[] settings;

    /// <summary>All of it has been gone through: only the end of the run is left, or not even that.</summary>
    public bool Complete => at >= steps.Count - 1 && at >= 0;
    /// <summary>For tests: the step it is at, and what it asks for.</summary>
    public int At => at;
    public int Count => steps.Count;
    public string Asks => order?.Do;

    void Start()
    {
        room = GetComponent<ThermalExperiment>();
        operatorIs = FindFirstObjectByType<OperatorInteraction>();
        run = FindFirstObjectByType<RunController>();
        stop = FindFirstObjectByType<EndRunButton>();
        threat = room != null ? room.Interference : null;
        station = threat != null ? threat.Station : null;
        if (room == null || operatorIs == null || station == null || stop == null) { enabled = false; return; }
        card = new TrainingCard(transform);
        marker = new TrainingMarker(card.Canvas);
        room.Aims = profile => profile == Cold ? coldAim : FirstNeutral;

        monitor = new TrainingMark(room.Screen.Glass);
        cold = new TrainingMark(room.ProfileKeys.Zone(Cold));
        neutral = new TrainingMark(room.ProfileKeys.Zone(Neutral));
        session = new TrainingMark(room.SessionLever);
        temperature = new TrainingMark(room.TemperatureLever);
        emotion = new TrainingMark(room.Screen, TerminalScreen.Spot.Emotion);
        gauge = new TrainingMark(room.Screen, TerminalScreen.Spot.Gauge);
        agitation = new TrainingMark(room.Screen, TerminalScreen.Spot.Agitation);
        handle = new TrainingMark(station.Handle);
        end = new TrainingMark(stop);
        foreach (var paper in FindObjectsByType<PaperBoard>(FindObjectsSortMode.None))
            if (paper.Kind == PaperKind.Protocol) folder = new TrainingMark(paper);
        settings = new TrainingMark[station.Settings];
        tried = new float[settings.Length];
        for (int i = 0; i < settings.Length; i++) settings[i] = new TrainingMark(station.SettingOf(i));

        Write();
        Loc.Changed += Again;
        GameKeys.Changed += Again;
    }

    void OnDestroy()
    {
        Loc.Changed -= Again;
        GameKeys.Changed -= Again;
        card?.Drop();
    }

    /// <summary>Another language, or other keys: it is said again.</summary>
    void Again() => saidWhy = null;

    // ---------------------------------------------------------------- how things are called

    static string Key(GameKey key) => Cap(GameKeys.Name(key));
    static string Cap(string key) => $"<color={FacilityUi.AmberHex}>[{key}]</color>";
    static string Named(PanelControl control) => Bright(control.Name);
    /// <summary>What is printed on a profile's key, without the PROFILE before it.</summary>
    string Named(int profile) => Bright(Loc.Desk(profile == Cold ? "COLD" : "NEUTRAL"));
    static string Bright(string what) => $"<color={FacilityUi.WhiteHex}>{what}</color>";
    static string Feels(Emotion e) => Bright(Loc.T(EmotionCatalog.Name(e)));
    static string Degrees(float t) => Bright($"{t:0} °C");
    static string Enter => Cap("ENTER");

    // ---------------------------------------------------------------- what is asked for again

    bool On(int profile) => room.ProfileKeys.Selected == profile;
    bool Feeling(Emotion e) => room.Emotions.Felt != null && room.Emotions.Felt.Emotion == e;

    /// <summary>How much of the text there has been time to read, 0 to 1: for steps that would be over by themselves before that.</summary>
    float ReadBy => saidWhy == null ? 0f : Mathf.Clamp01(age / (saidWhy.Length / 22f));

    /// <summary>The first of these that isn't null.</summary>
    static Order First(params Order[] orders) => Array.Find(orders, o => o != null);

    Order Running() => room.IsRunning ? null : new Order
    {
        Do = Loc.F("THE EXPERIMENT HAS STOPPED. CLICK THE {0} LEVER", Named(room.SessionLever)), Mark = session, Tone = TrainingCard.Tone.Repair,
    };

    Order Profile(int which, bool again) => On(which) ? null : new Order
    {
        Do = Loc.F("PRESS THE {0} KEY", Named(which)), Mark = which == Cold ? cold : neutral, Tone = again ? TrainingCard.Tone.Repair : TrainingCard.Tone.Plain,
    };

    /// <summary>To the target: the lever is marked until it is set right, and then the reading that follows it.</summary>
    Order Target(bool again)
    {
        if (room.InBand) return null;
        float off = room.TargetTemperature - room.LeverTemperature;
        bool set = Mathf.Abs(off) <= room.TargetBand;
        return new Order
        {
            Do = set ? Loc.F("WAIT: THE CHAMBER IS ON ITS WAY TO {0}", Degrees(room.TargetTemperature))
                : Loc.F(off < 0f ? "COLDER: {0} TO THE LEFT, UNTIL IT READS ABOUT {1}" : "HOTTER: {0} TO THE RIGHT, UNTIL IT READS ABOUT {1}", Named(room.TemperatureLever), Degrees(room.TargetTemperature)),
            Now = $"{room.Temperature:0} °C", Mark = set ? gauge : temperature, Far = room.Closeness, Tone = again ? TrainingCard.Tone.Repair : TrainingCard.Tone.Plain,
        };
    }

    // ---------------------------------------------------------------- the steps

    void Add(string chapter, Func<string> why, Func<Order> what, Func<bool> done, Action begin = null, Action skip = null, bool read = false) =>
        steps.Add(new Step { Chapter = chapter, Why = why, What = what, Done = done, Begin = begin, Skip = skip, Read = read });

    void Write()
    {
        const string room1 = "THE CONTROL ROOM", room2 = "THE EXPERIMENT", room3 = "THE SUBJECT", room4 = "KNOWLEDGE", room5 = "WHEN IT GOES WRONG", room6 = "ON YOUR OWN";
        var eyes = operatorIs.transform;

        // ---- the room
        Add(room1, () => Loc.T("Welcome, Doctor. The mouse is your head: only you turn the view, and nothing here ever will."),
            () => new Order { Do = Loc.T("LOOK ABOUT WITH THE MOUSE"), Far = held / 110f },
            () => held >= 110f, () => looked = eyes.rotation);
        Add(room1, () => Loc.T("You are on your feet, and there are things behind you that you will have to walk to."),
            () => new Order { Do = Loc.F("WALK WITH {0}", $"{Key(GameKey.Forward)} {Key(GameKey.Left)} {Key(GameKey.Back)} {Key(GameKey.Right)}"), Far = held / 1.6f },
            () => held >= 1.6f, () => stood = operatorIs.Feet);
        Add(room1, () => Loc.T("The camera shows the chamber with SCP-939 in it. Under the picture are the readings, and beside it is how the subject is. The same key takes you back."),
            () => new Order { Do = Loc.F("GO TO THE DESK, LOOK AT THE MONITOR AND PRESS {0} FOR A CLOSER LOOK", Key(GameKey.CloserLook)), Mark = monitor },
            () => operatorIs.Closer && marker.Aimed);

        // ---- the experiment
        Add(room2, () => Loc.T("A profile is what the chamber does to the subject, and each one brings out another emotion. COLD is one that it likes."),
            () => new Order { Do = Loc.F("AIM AT THE {0} KEY AND PRESS IT WITH {1}", Named(Cold), Key(GameKey.Grab)), Mark = cold },
            () => On(Cold));
        Add(room2, () => Loc.T("This lever starts the experiment and stops it. It only pays while it is running, and it only runs while there is power."),
            () => First(Profile(Cold, true), new Order { Do = Loc.F("START IT: CLICK THE {0} LEVER", Named(room.SessionLever)), Mark = session }),
            () => room.IsRunning);
        Add(room2, () => Loc.T("Levers, sliders and knobs are held and worked. This one says how hot it shall be: upright is the middle, left is colder, right is hotter."),
            () => First(Running(), new Order { Do = Loc.F("HOLD {0} WITH {1} AND TURN THE WHEEL, OR HOLD {2} AND MOVE THE MOUSE", Named(room.TemperatureLever), Key(GameKey.Grab), Key(GameKey.ByHand)), Mark = temperature, Far = held / 3f }),
            () => held >= 3f, () => lastIndex = room.TemperatureLever.Index);
        Add(room2, () => Loc.T("The subject answers at one temperature only: the TARGET. The chamber follows the lever in a few seconds. What you hold stays in your hand while you look up at the monitor."),
            () => First(Running(), Profile(Cold, true), Target(false), new Order { Do = Loc.T("THAT IS IT: LEAVE THE LEVER WHERE IT IS"), Mark = gauge, Far = 1f }),
            () => room.InBand && On(Cold) && held > 0.8f);

        // ---- the subject
        Add(room3, () => Loc.T("Held on its target, a profile brings out its emotion. That takes about three seconds, and it lasts for as long as you stay there."),
            () => First(Running(), Profile(Cold, true), Target(true), new Order { Do = Loc.T("STAY ON THE TARGET UNTIL THE SUBJECT FEELS SOMETHING"), Mark = emotion, Far = Mathf.Min(Feeling(Emotion.Happiness) ? 1f : room.Emotions.RisingBy, ReadBy) }),
            () => Feeling(Emotion.Happiness) && ReadBy >= 1f);
        Add(room3, () => Loc.F("{0}: this line says what the subject feels. Some emotions calm it and pay little, like this one. Others pay twice as much, and stir it up.", Feels(Emotion.Happiness)),
            () => new Order { Do = Loc.F("LOOK AT THE EMOTION ON THE MONITOR, OR PRESS {0}", Enter), Mark = emotion, Far = Mathf.Min(held / 1.6f, ReadBy) },
            () => held >= 1.6f && ReadBy >= 1f, read: true);
        Add(room3, () => Loc.F("NEUTRAL brings out {0} in this subject, and that one pays. Every subject is different: finding out what brings out what is the work.", Feels(Emotion.Surprise)),
            () => First(Running(), Profile(Neutral, false), Target(false), new Order { Do = Loc.F("STAY ON THE TARGET UNTIL IT FEELS {0}", Feels(Emotion.Surprise)), Mark = emotion, Far = room.Emotions.RisingBy }),
            () => Feeling(Emotion.Surprise));
        Add(room3, () => Loc.T("The price is AGITATION. It climbs for as long as the subject feels this. When the bar is full containment breaks, and all that the run has gathered is lost."),
            () => First(Running(), Profile(Neutral, true), Target(true), new Order { Do = Loc.T("STAY, AND WATCH AGITATION TURN AMBER"), Mark = agitation, Far = room.Agitation / 0.55f, Now = Percent(room.Agitation) }),
            () => room.Agitation >= 0.55f);
        Add(room3, () => Loc.T("Now calm it. Stopping the experiment calms nothing: only another emotion does. Take what pays, go back to what calms, and be quick about it."),
            () =>
            {
                var o = First(Running(), Profile(Cold, false), Target(false), new Order { Do = Loc.T("STAY ON THE TARGET UNTIL AGITATION IS LOW"), Mark = agitation, Far = Mathf.InverseLerp(0.6f, 0.2f, room.Agitation) });
                o.Now = Percent(room.Agitation);
                return Danger(o);
            },
            () => room.Agitation <= 0.2f);

        // ---- knowledge
        Add(room4, () => Loc.T("Knowledge comes in every second: what this run has, how fast, and what multiplies it. The first time that a choice brings out an emotion there is a PACK on top. The bar is the desk's power: about 60 seconds of running, though in training it holds."),
            () => new Order { Do = Loc.F("READ THE CARD, THEN PRESS {0}", Enter), Mark = Knowledge() },
            () => false, read: true);
        Add(room4, () => Loc.T("Right on the target it comes in almost twice as fast, but the target moves every 20 to 34 seconds. Follow it gently: a temperature that swings to and fro stirs the subject."),
            () => First(Running(), Profile(Cold, true), Target(false), new Order { Do = Loc.T("ON IT AGAIN"), Mark = gauge, Far = 1f }),
            () => room.InBand && On(Cold) && held > 0.8f && age > 1f, () => { coldAim = NextCold; room.Retarget(); }, () => { coldAim = NextCold; });
        Add(room4, () => Loc.T("You need not remember any of it. The first sheet says how the protocol is run; the second fills in what each choice brings out in this subject, whether it calms or stirs, and what it pays."),
            () =>
            {
                var up = RunPapers.Current != null ? RunPapers.Current.Reading : null;
                if (held >= 2.5f) return new Order { Do = Loc.F("PUT IT AWAY WITH {0}", Key(GameKey.ReadFile)), Far = 1f };
                if (up == PaperKind.Subject) return new Order { Do = Loc.T("THAT IS WHAT YOU HAVE FOUND OUT SO FAR"), Far = held / 2.5f };
                if (up != null) return new Order { Do = Loc.F("TURN TO THE SUBJECT'S SHEET WITH {0}", Cap("2")) };
                return new Order { Do = Loc.F("OPEN THE FOLDER WITH {0}", Key(GameKey.ReadFile)), Mark = folder };
            },
            () => held >= 2.5f && (RunPapers.Current == null || RunPapers.Current.Reading == null), skip: () => RunPapers.Current?.Close());

        // ---- when it goes wrong
        Add(room5, () => Loc.F("The subject has got into a control: its light is grey and stutters, and it does nothing. Each one that is out costs 30% of the knowledge. A key is hit until it lights; {0} is worked to and fro.", Named(room.TemperatureLever)),
            // It has to be running for what comes next.
            () => (wrote && !room.TemperatureLever.Faulty ? Running() : null) ?? new Order { Do = Loc.F("HOLD {0} AND WORK IT BACK AND FORTH UNTIL IT LIGHTS", Named(room.TemperatureLever)), Mark = temperature, Far = room.TemperatureLever.Contact },
            () => wrote && !room.TemperatureLever.Faulty && room.IsRunning, () => { wrote = false; }, () => room.TemperatureLever.Mend());
        Add(room5, () => Loc.T("An ANOMALY. This is how you know one: the lamps sag, the walls change, there are voices or shadows, and the terminal logs it in red. It has your room in about 26 seconds, and with it the run. Here it waits."),
            () => new Order { Do = Loc.F("STOP THE EXPERIMENT: CLICK THE {0} LEVER", Named(room.SessionLever)), Mark = session, Tone = TrainingCard.Tone.Danger },
            () => !room.IsRunning, () => threat.Trigger(Anomaly.ManyVoices), () => { });
        Add(room5, () => Loc.T("With the experiment stopped it only grows at half the speed. What gets rid of it is the station on the wall behind the desk. Every room has one, with a notice beside it."),
            () => new Order { Do = Loc.T("TURN ROUND AND WALK TO THE STATION"), Mark = handle, Now = $"{ToStation:0.0} m", Far = Mathf.InverseLerp(first, 0.95f, ToStation) },
            () => ToStation < 0.95f, () => first = Mathf.Max(ToStation, 1.5f), () => { });
        Add(room5, () => Loc.T("Somewhere on these two wheels is a setting that clears it, another one every time. Only the handle can tell: it goes round as far as the setting is good. Let go when it stops, or it slips."),
            () => First(StopIt(), new Order { Do = Loc.F("PULL {0}: HOLD {1} ON IT", Named(station.Handle), Key(GameKey.Grab)), Mark = handle, Far = station.Handle.Turn }),
            () => station.Answered && !station.Handle.Pulling || !threat.Blocking);
        Add(room5, () => Loc.T("Now read the light in each wheel. It runs forward where more is wanted and back where less is, and it is green where it is right. Set them, pull again, and go on until the handle goes all the way."),
            Settle, () => !threat.Blocking, () => tests = -1, () => threat.Dismiss());
        Add(room5, () => Loc.T("The room is yours again, and nothing of the run is lost. In a real run: see it, stop, turn round, pull, set, pull. Then go on."),
            () => new Order { Do = Loc.F("GO BACK TO THE DESK AND CLICK THE {0} LEVER", Named(room.SessionLever)), Mark = session },
            () => room.IsRunning, () => { if (threat.Blocking) threat.Dismiss(); });

        // ---- alone
        Add(room6, () => Loc.T("Now without help. Let it feel what pays, watch AGITATION, and calm it before the bar is red. The target moves by itself from here on."),
            () =>
            {
                float got = Mathf.Max(0f, room.Ledger.Gathered - before);
                var o = First(Running(), new Order { Do = Loc.F("GATHER {0} KNOWLEDGE", FacilityUi.Num(Gather)) });
                o.Far = got / Gather;
                o.Now = $"{FacilityUi.Num(Mathf.Min(got, Gather))} / {FacilityUi.Num(Gather)}";
                return Danger(o);
            },
            () => room.Ledger.Gathered - before >= Gather, () => { before = room.Ledger.Gathered; room.Aims = null; });
        Add(room6, () => Loc.T("A run ends when the power is out, or when you say so. Only then is its knowledge filed, and yours to spend on upgrades. Ending in time beats losing it all."),
            () => new Order { Do = Loc.F("HOLD {0} DOWN UNTIL IT GOES RIGHT IN", Named(stop)), Mark = end, Far = stop.Pushed },
            () => stop.Spent);
    }

    TrainingMark Knowledge()
    {
        if (knowledge == null)
        {
            var found = FindFirstObjectByType<KnowledgeCard>();
            if (found != null && found.Card != null) knowledge = new TrainingMark(found.Card);
        }
        return knowledge;
    }

    static string Percent(float part) => $"{part * 100f:0}%";

    /// <summary>Says what would come next in a real run, while it is close.</summary>
    Order Danger(Order o)
    {
        if (room.Agitation < 0.85f) return o;
        o.Why = Loc.T("TOO FAR. In a real run containment would break in a moment, and all of this would be lost. COLD, on its target, calms it.");
        o.Tone = TrainingCard.Tone.Danger;
        return o;
    }

    float ToStation => Vector3.ProjectOnPlane(station.Handle.HandPoint - operatorIs.Feet, Vector3.up).magnitude;

    /// <summary>The station does nothing while the experiment runs.</summary>
    Order StopIt() => !room.IsRunning ? null : new Order
    {
        Do = Loc.F("STOP THE EXPERIMENT: CLICK THE {0} LEVER", Named(room.SessionLever)), Mark = session, Tone = TrainingCard.Tone.Repair,
    };

    /// <summary>One wheel after another, as the last pull said, and then another pull.</summary>
    Order Settle()
    {
        var stopped = StopIt();
        if (stopped != null) return stopped;
        if (tests != station.Tests && !station.Testing)
        {
            tests = station.Tests;
            for (int i = 0; i < tried.Length; i++) tried[i] = Turned(i);
        }
        if (!station.Testing && station.Answered)
            for (int i = 0; i < settings.Length; i++)
            {
                int way = station.Wanted(i);
                float turned = (Turned(i) - tried[i]) * way;
                // One that is as far as it goes that way has been turned enough.
                if (way == 0 || turned >= Moved || way > 0 && Turned(i) > 0.985f || way < 0 && Turned(i) < 0.015f) continue;
                return new Order
                {
                    Do = Loc.F(way > 0 ? "MORE {0}: ITS LIGHT RUNS FORWARD" : "LESS {0}: ITS LIGHT RUNS BACK", Named(station.SettingOf(i))), Mark = settings[i], Far = Mathf.Clamp01(turned / Moved),
                };
            }
        return new Order { Do = Loc.F("PULL {0} AGAIN, AND LET GO WHEN IT STOPS", Named(station.Handle)), Mark = handle, Far = station.Handle.Turn };
    }

    float Turned(int axis) => station.SettingOf(axis) is FreeControl free ? free.Value : 0f;

    // ---------------------------------------------------------------- going through them

    void Update()
    {
        bool wanted = !FacilityUi.ModalOpen && !operatorIs.Locked && (run == null || !run.Over);
        float real = Time.unscaledDeltaTime, dt = Time.deltaTime;
        // The room settles first, and the player with it.
        if (at < 0) { if (Time.timeSinceLevelLoad > 1.6f && wanted) To(0); card.Tick(real, false); return; }
        if (at >= steps.Count) { marker.Tick(null, null, real); card.Tick(real, false); return; }

        var step = steps[at];
        if (wanted && dt > 0f)
        {
            if (doneFor >= 0f)
            {
                doneFor += dt;
                if (doneFor > (step.Read ? 0.35f : 0.85f)) To(at + 1);
            }
            else Work(step, dt);
        }
        // Eyes that have moved since are asked where they are now, after them (LateUpdate).
        card.Tick(real, wanted);
    }

    void LateUpdate()
    {
        if (at < 0 || at >= steps.Count) return;
        bool wanted = !FacilityUi.ModalOpen && !operatorIs.Locked && (run == null || !run.Over);
        marker.Tick(wanted && doneFor < 0f ? order?.Mark : null, Camera.main, Time.unscaledDeltaTime);
    }

    void Work(Step step, float dt)
    {
        age += dt;
        Measure(dt);
        order = step.What();
        string why = order.Why ?? step.Why();
        if (why != saidWhy || order.Tone != saidTone)
        {
            saidWhy = why;
            saidTone = order.Tone;
            card.Say($"{Loc.T("TRAINING")}  //  {Loc.T(step.Chapter)}", $"{at + 1} / {steps.Count}", at / (float)steps.Count, why, order.Tone);
        }
        var keyboard = Keyboard.current;
        bool stuck = age > SkipAfter && !step.Read && at < steps.Count - 1;
        card.Do(order.Do, order.Far, order.Now, stuck ? $"{Cap(Loc.T("BACKSPACE"))} {Loc.T("SKIP THIS STEP")}" : at < 3 ? $"{Cap("ESC")} {Loc.T("LEAVE THE TRAINING")}" : "");
        bool on = step.Read && keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame);
        if (stuck && keyboard != null && keyboard.backspaceKey.wasPressedThisFrame)
        {
            step.Skip?.Invoke();
            UiSounds.Tick();
            To(at + 1);
            return;
        }
        if (!on && !step.Done()) return;
        doneFor = 0f;
        card.Done();
        UiSounds.Chime();
    }

    /// <summary>What a step counts by itself: how far the eyes have turned, the feet gone, a lever been moved, a line been read.</summary>
    void Measure(float dt)
    {
        switch (at)
        {
            case 0:
                held += Quaternion.Angle(looked, operatorIs.transform.rotation);
                looked = operatorIs.transform.rotation;
                break;
            case 1:
                held += Vector3.Distance(stood, operatorIs.Feet);
                stood = operatorIs.Feet;
                break;
            case 5:
                held += Mathf.Abs(room.TemperatureLever.Index - lastIndex);
                lastIndex = room.TemperatureLever.Index;
                break;
            case 6: case 13: held = room.InBand && On(Cold) ? held + dt : 0f; break;
            // It counts as read once it has all been written.
            case 8: if (marker.Aimed && card.Written) held += dt; break;
            case 14: if (RunPapers.Current != null && RunPapers.Current.Reading == PaperKind.Subject) held += dt; break;
            // It fails as soon as nobody's hand is on it.
            case 15:
                if (!wrote && operatorIs.Grabbed != room.TemperatureLever && age > 0.3f) { room.TemperatureLever.Fail(); wrote = true; }
                break;
        }
    }

    void To(int next)
    {
        at = next;
        age = held = 0f;
        doneFor = -1f;
        order = null;
        saidWhy = null;
        if (at < steps.Count) steps[at].Begin?.Invoke();
    }

    /// <summary>What there is to remember, for the report at the end.</summary>
    public static string[] Lessons => new[]
    {
        Loc.T("Pick a profile, start, and follow the target with the lever."),
        Loc.T("An emotion that pays stirs the subject. Go back to one that calms it before the bar is red."),
        Loc.T("Every choice pays a pack the first time that it brings its emotion out: try them all."),
        Loc.T("A control whose light has gone grey is worked until it lights again."),
        Loc.T("Lamps, walls, voices, a red line: stop, turn round, pull, set the wheels by their light, pull."),
        Loc.T("Only what is filed is yours. End the run while there is something to file."),
    };
}
