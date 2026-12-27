using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// "The Cured", outside the control room: SCP-049's patients come up the hall while the interference
/// lasts. The first is the doctor whose badge was read: he is seen far off by the experiment room, comes
/// on to where the halls cross, then to the glass, and beats on it with bloody hands. At the end he is in
/// a doorway, beating on the shutter or on its frame, and there is another one at the window. They
/// have no patience. The flashlight held on one of them burns him away for a while; sealing the room sends them all off.
///
/// The bodies are made from a store pack that is not in the repo (CuredBuilder). Without it there is no
/// visit, and the blows fall on the doors from somebody nobody sees (ControlRoomAnomalyFx).
/// </summary>
public class CuredVisit : MonoBehaviour
{
    public static CuredVisit Current { get; private set; }

    const uint FaceLayer = 1u << 6;
    static readonly Color Blood = new Color(0.55f, 0.035f, 0.025f);

    [Tooltip("Null in a copy of the project without the store packs.")]
    [SerializeField] CuredBody body;
    [SerializeField] ExperimentController experiment;
    [SerializeField] Office office;
    [SerializeField] OperatorInteraction view;
    [SerializeField] ControlRoomAnomalyFx fx;

    /// <summary>One of them: where he is, where he is going, and the blow he is in the middle of.</summary>
    sealed class One
    {
        public CuredBody body;
        public BeamBurn undone;
        public float lit;
        public Light glow;
        public Office.Spot[] way;
        public int at;
        public Office.Place upTo;
        public Vector3 position, goal, facing = Vector3.forward;
        public bool walking, stung, leaving;
        public float nextMove, landAt = -1f, freeAt, moanAt, force, stepLeft, blinkAt = -1f, appearAt = -1f;
        public float back;
        public HallLamp darkened;
        public float darkUntil;
        public int blinkTo;

        public Office.Spot Spot => way != null ? way[at] : null;
        public bool Out => body != null && body.Visible;
        public bool There => Out && !walking && !leaving && blinkAt < 0f && Spot != null && Spot.place >= Office.Place.Glass;
    }

    readonly One[] ones = { new One(), new One() };
    const float BurnFor = 1.5f;
    ContainmentInterference director;
    OperatorFlashlight torch;
    Camera eye;
    bool running;
    int seeds;

    /// <summary>At least one of them can be seen in the halls.</summary>
    public bool Out => ones[0].Out || ones[1].Out;
    /// <summary>Whether there is anybody to show: without the store packs they are only heard.</summary>
    public bool HasBodies => ones[0].body != null;
    /// <summary>How near the nearest is, as HallStalker counts it.</summary>
    public float Nearness { get; private set; }

    public void Configure(CuredBody prefab, ExperimentController e, Office o, OperatorInteraction v, ControlRoomAnomalyFx effects)
    {
        body = prefab; experiment = e; office = o; view = v; fx = effects;
    }

    void Awake() => Current = this;

    /// <summary>Another of them, for an ending (Ending049), on a layer and lit by whom it is told; null without the store packs. who: 0 is the doctor in his white coat. walks: which way of standing and walking, or his own.</summary>
    public CuredBody Another(int who, Transform parent, uint lights, int layer = 0, int walks = -1)
    {
        if (body == null) return null;
        var one = Instantiate(body, parent);
        one.name = "SCP_049_2_of_the_ending" + who;
        one.Become(who, walks);
        foreach (var t in one.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        foreach (var r in one.GetComponentsInChildren<Renderer>(true)) r.renderingLayerMask = lights;
        one.Visible = false;
        return one;
    }

    void Start()
    {
        director = experiment != null ? experiment.Interference : null;
        eye = view != null ? view.GetComponent<Camera>() : null;
        torch = view != null ? view.GetComponent<OperatorFlashlight>() : null;
        // Only SCP-049 has any.
        if (body == null || director == null || office == null || experiment.Profile == null || System.Array.IndexOf(experiment.Profile.Interferences, Anomaly.TheCured) < 0) { enabled = false; return; }
        for (int i = 0; i < ones.Length; i++)
        {
            ones[i].body = Instantiate(body, transform);
            ones[i].body.name = "SCP_049_2_" + i;
            ones[i].body.Become(i);
            RoomMelt.Spare(ones[i].body.transform);
            ones[i].body.Visible = false;
            ones[i].glow = Glow(i);
        }
        director.CountermeasureFired += OnCountermeasure;
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
        if (director != null) director.CountermeasureFired -= OnCountermeasure;
    }

    /// <summary>The monitor's light on a face close to the glass, as HallStalker has it.</summary>
    Light Glow(int i)
    {
        var l = new GameObject("CuredGlow" + i).AddComponent<Light>();
        l.transform.SetParent(transform, false);
        l.type = LightType.Spot;
        l.spotAngle = 78f;
        l.innerSpotAngle = 14f;
        l.range = 3.4f;
        l.shadows = LightShadows.None;
        l.color = new Color(0.84f, 1f, 0.9f);
        l.renderingLayerMask = (int)FaceLayer;
        l.GetUniversalAdditionalLightData().renderingLayers = FaceLayer;
        l.enabled = false;
        return l;
    }

    // ---------------------------------------------------------------- coming and going

    void Update()
    {
        float t = Time.time, dt = Time.deltaTime;
        bool cured = director.Active == Anomaly.TheCured;
        bool covered = Ending.Current != null;
        if (cured && !running) Begin();
        else if (!cured && running && !(director.Lost && !covered)) End(covered);
        if (running && cured) Send(director.Stage, director.Severity);
        float near = 0f;
        foreach (var one in ones)
        {
            Step(one, t, dt);
            if (one.Out && one.Spot != null) near = Mathf.Max(near, one.Spot.place switch { Office.Place.Far => 0.12f, Office.Place.Hall => 0.34f, Office.Place.Glass => 0.74f, _ => 0.9f });
        }
        Nearness = near;
    }

    void Begin()
    {
        running = true;
        // Up a hall that has a window and a door on it; the other comes up another way.
        int first = -1, from = Random.Range(0, office.Routes.Length);
        for (int i = 0; i < office.Routes.Length && first < 0; i++)
        {
            int r = (from + i) % office.Routes.Length;
            if (Index(office.Routes[r].spots, Office.Place.Glass) >= 0 && Index(office.Routes[r].spots, Office.Place.Door) >= 0) first = r;
        }
        if (first < 0) first = from;
        int second = first;
        for (int i = 1; i < office.Routes.Length; i++)
        {
            int r = (first + i) % office.Routes.Length;
            if (Index(office.Routes[r].spots, Office.Place.Glass) >= 0) { second = r; break; }
        }
        for (int i = 0; i < ones.Length; i++)
        {
            var one = ones[i];
            one.way = office.Routes[i == 0 ? first : second].spots;
            one.at = 0;
            one.upTo = Office.Place.Far;
            one.stung = one.leaving = one.walking = false;
            one.blinkAt = one.landAt = -1f;
            one.appearAt = i == 0 ? Time.time + 1.1f : -1f;
        }
    }

    static int Index(Office.Spot[] way, Office.Place place) => System.Array.FindIndex(way, s => s.place == place);

    /// <summary>How far on each of them should be by now.</summary>
    void Send(int stage, float severity)
    {
        ones[0].upTo = stage <= 1 ? Office.Place.Hall : stage == 2 ? Office.Place.Glass : Index(ones[0].way, Office.Place.Door) >= 0 ? Office.Place.Door : Office.Place.Glass;
        if (stage < 3 || ones[1].Out || ones[1].appearAt > 0f || ones[1].leaving) return;
        // "There are more of them."
        ones[1].upTo = Office.Place.Glass;
        ones[1].at = Index(ones[1].way, Office.Place.Glass);
        if (ones[1].at < 0) return;
        ones[1].appearAt = Time.time + 1.4f;
        Darken(ones[1], ones[1].Spot);
    }

    void End(bool atOnce)
    {
        running = false;
        foreach (var one in ones)
        {
            one.appearAt = -1f;
            if (!one.Out) continue;
            if (atOnce) { Vanish(one); continue; }
            // They lose interest between one flicker of the lamp and the next.
            one.leaving = true;
            one.walking = false;
            one.landAt = -1f;
            one.blinkAt = Time.time + Random.Range(0.5f, 1.1f);
        }
    }

    /// <summary>The shutters fall on them.</summary>
    void OnCountermeasure(Anomaly chosen)
    {
        if (!running) return;
        foreach (var one in ones) if (one.There) { one.body.Flinch(); Moan(one, 0.9f); }
    }

    void Step(One one, float t, float dt)
    {
        if (one.darkened != null && t >= one.darkUntil) { one.darkened.Dim = 1f; one.darkened = null; }
        if (one.appearAt > 0f && t >= one.appearAt) { one.appearAt = -1f; Appear(one); }
        if (!one.Out) { one.glow.enabled = false; return; }
        if (one.leaving)
        {
            if (t >= one.blinkAt - 0.1f) Darken(one, one.Spot);
            if (t >= one.blinkAt) { Vanish(one); return; }
        }
        else if (one.blinkAt > 0f)
        {
            if (t >= one.blinkAt) { one.blinkAt = -1f; one.at = one.blinkTo; Appear(one); }
        }
        else if (one.walking) Walk(one, dt);
        else if (one.Spot.place < one.upTo && t >= one.nextMove && t >= one.freeAt) Advance(one);

        if (torch != null && !one.leaving)
        {
            torch.Meets(one.body.Mouth);
            bool lit = torch.Lights(one.body.Mouth, HallStalker.HeadSize);
            one.lit = lit ? one.lit + dt * torch.Level : Mathf.Max(0f, one.lit - dt * 0.6f);
            if (one.undone == null) one.undone = BeamBurn.Of(one.body.gameObject, 1.8f);
            one.undone.Set(one.lit / BurnFor, one.body.Mouth, torch.Beam.transform.forward);
            if (one.lit >= BurnFor)
            {
                Moan(one, 0.6f);
                one.undone.Gone(one.body.Mouth, torch.Beam.transform.forward);
                torch.Falter(0.22f);
                Vanish(one);
                // He comes up the same hall again, from its far end.
                one.at = 0;
                one.appearAt = t + Random.Range(5f, 8f);
                experiment.Banished(0.06f, "The light went through him. He will be back.");
                return;
            }
        }
        if (one.landAt > 0f && t >= one.landAt) Land(one);
        if (one.freeAt > 0f && t >= one.freeAt && !one.walking && !one.leaving) { one.freeAt = 0f; one.body.Stand(); }
        if (t >= one.moanAt) Moan(one, one.Spot.place >= Office.Place.Glass ? 0.8f : 0.55f);
        // A falling shutter drives him back out of the doorway; when it rises he is still there.
        bool shut = one.Spot.place == Office.Place.Door && one.Spot.door >= 0 && (office.Doors[one.Spot.door].Closing || office.Doors[one.Spot.door].Shut);
        if (shut && one.back <= 0f) one.body.Flinch();
        one.back = Mathf.MoveTowards(one.back, shut ? 0.95f : 0f, dt * (shut ? 4.5f : 0.6f));
        one.body.transform.SetPositionAndRotation(one.position + Outward(one) * one.back, Quaternion.LookRotation(one.facing));
        if (eye != null)
        {
            float d = Vector3.Distance(one.position, eye.transform.position);
            // Far off he walks with his head down. Then it comes up.
            one.body.Look(eye.transform.position, one.walking ? Mathf.InverseLerp(7f, 4f, d) * 0.7f : one.Spot.place == Office.Place.Far ? 0.25f : 1f);
            Seen(one);
        }
        Shine(one, dt);
    }

    void Appear(One one)
    {
        var s = one.Spot;
        one.walking = false;
        one.position = Stop(one, s);
        one.facing = Toward(one, s);
        one.nextMove = Time.time + (s.place == Office.Place.Far ? Random.Range(1.2f, 2f) : Random.Range(0.5f, 1.2f));
        one.moanAt = Time.time + Random.Range(0.4f, 1.6f);
        one.freeAt = one.back = 0f;
        one.body.Visible = true;
        Lean(one);
        one.body.transform.SetPositionAndRotation(one.position, Quaternion.LookRotation(one.facing));
        one.body.Stand();
    }

    /// <summary>Where he stops: at a window, close enough for his hands to land on it.</summary>
    Vector3 Stop(One one, Office.Spot s)
    {
        if (s.place != Office.Place.Glass || s.pane < 0) return s.point;
        var pane = office.Panes[s.pane];
        float gap = Vector3.Dot(pane.Centre - s.point, pane.Inward);
        return s.point + pane.Inward * Mathf.Max(0f, gap - one.body.Reach - 0.02f);
    }

    /// <summary>His hands come to rest on the window he stands at.</summary>
    void Lean(One one)
    {
        var s = one.Spot;
        if (s.place == Office.Place.Glass && s.pane >= 0) one.body.Against(office.Panes[s.pane].Centre, office.Panes[s.pane].Inward);
        else one.body.Against(Vector3.zero, Vector3.zero);
    }

    /// <summary>Which way he faces there: square to what he beats on, a little towards whoever is inside.</summary>
    Vector3 Toward(One one, Office.Spot s)
    {
        var to = eye != null ? Flat(eye.transform.position - one.position) : Vector3.forward;
        if (s.place == Office.Place.Glass && s.pane >= 0) return Flat(Vector3.Slerp(office.Panes[s.pane].Inward, to, 0.35f));
        return to;
    }

    /// <summary>Straight out of the doorway he is in: the doors are in walls square to the room.</summary>
    Vector3 Outward(One one)
    {
        var d = one.position - view.HomePosition;
        return Mathf.Abs(d.x) > Mathf.Abs(d.z) ? Vector3.right * Mathf.Sign(d.x) : Vector3.forward * Mathf.Sign(d.z);
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-5f ? v.normalized : Vector3.forward; }

    void Advance(One one)
    {
        int next = one.at + 1;
        if (next >= one.way.Length || one.way[next].place > one.upTo) return;
        var to = one.way[next];
        // Where the floor is clear he walks it; round a corner or in the dark he is only suddenly nearer.
        var goal = Stop(one, to);
        if (to.walk && HallStalker.WayClear(one.position, goal))
        {
            one.at = next;
            one.goal = goal;
            one.walking = true;
            Lean(one);
            one.stepLeft = 0f;
            one.body.Walk(1.1f);
            return;
        }
        one.blinkTo = next;
        one.blinkAt = Time.time + 0.12f;
        Darken(one, one.Spot);
        if (to.lamp >= 0 && to.lamp != one.Spot.lamp) office.Lamps[to.lamp].Flicker(0.7f, 0.9f);
        if (one.Spot.place >= Office.Place.Glass && fx != null) fx.Outage(0.2f);
    }

    void Walk(One one, float dt)
    {
        var to = one.goal - one.position;
        to.y = 0f;
        float distance = to.magnitude, step = Mathf.Max(0.3f, one.body.Stride) * 1.1f * dt;
        if (distance <= step + 0.02f)
        {
            one.position = one.goal;
            one.walking = false;
            one.nextMove = Time.time + Random.Range(0.3f, 1f);
            one.body.Stand();
            return;
        }
        // Square to the window as he comes up to it.
        var way = distance < 0.7f ? Toward(one, one.Spot) : to / distance;
        one.facing = Vector3.Slerp(one.facing, way, 1f - Mathf.Exp(-3.5f * dt)).normalized;
        one.position += to / distance * step;
        one.stepLeft -= step;
        if (one.stepLeft > 0f) return;
        one.stepLeft = 0.42f;
        // One foot lands, the other is dragged.
        OfficeAmbience.At(one.position, OfficeAudio.Step(seeds % 2 == 0 ? 0 : 2, seeds % 4), 0.5f, Random.Range(0.8f, 0.92f), 15f);
        if (seeds++ % 4 == 0) OfficeAmbience.At(one.position, OfficeAudio.Scrape(Random.Range(0, 3)), 0.16f, 0.8f, 11f);
        foreach (var lamp in office.Lamps)
            if (Vector3.ProjectOnPlane(lamp.Point - one.position, Vector3.up).sqrMagnitude < 1.2f) lamp.Flicker(0.4f, 0.5f);
    }

    void Darken(One one, Office.Spot s)
    {
        if (s == null || s.lamp < 0) return;
        var lamp = office.Lamps[s.lamp];
        if (one.darkened == lamp) return;
        lamp.Flicker(0.7f, 0.85f);
        if (one.darkened != null) one.darkened.Dim = 1f;
        one.darkened = lamp;
        lamp.Dim = 0f;
        one.darkUntil = Time.time + 0.34f;
    }

    void Vanish(One one)
    {
        one.body.Visible = false;
        one.lit = 0f;
        one.leaving = one.walking = false;
        one.blinkAt = one.landAt = -1f;
        one.glow.enabled = false;
        one.glow.intensity = 0f;
    }

    // ---------------------------------------------------------------- what they do

    /// <summary>
    /// The interference wants a blow struck. Whichever of them stands at something swings at it; the
    /// blow is felt when his hand lands. False when nobody is out there to be seen doing it.
    /// </summary>
    public bool Blow(float strength)
    {
        if (!Out) return false;
        int from = seeds++ % ones.Length;
        for (int i = 0; i < ones.Length; i++)
        {
            var one = ones[(from + i) % ones.Length];
            if (!one.There || one.freeAt > 0f) continue;
            float pace = Mathf.Lerp(1f, 1.45f, strength);
            one.body.Swing(pace);
            one.force = strength;
            one.landAt = Time.time + one.body.ContactSeconds / pace;
            one.freeAt = Time.time + one.body.SwingSeconds / pace * 0.92f;
            if (Random.value < 0.4f) one.moanAt = Mathf.Min(one.moanAt, Time.time);
            break;
        }
        return true;
    }

    void Land(One one)
    {
        one.landAt = -1f;
        var s = one.Spot;
        var at = one.body.Fist;
        if (s.place == Office.Place.Glass && s.pane >= 0)
        {
            var pane = office.Panes[s.pane];
            // Beside his face, not over it: he has to be seen.
            at = Through(pane, at);
            float off = Vector3.Dot(at - Through(pane, one.body.Mouth), pane.Along) + Random.Range(-0.1f, 0.1f);
            at += pane.Along * (Mathf.Sign(off) * Mathf.Max(0f, 0.27f - Mathf.Abs(off))) + Vector3.up * Random.Range(-0.12f, 0.1f);
            at = pane.Point(at);
            pane.Press(at, Random.Range(-32f, 32f), Blood);
            pane.Rattle(1f);
            pane.Star(at, one.force * 0.45f);
            OfficeAmbience.At(at, SoundBank.Any("GlassBlow") ?? AnomalyAudio.Thud(Random.Range(0, 5)), 0.65f + 0.35f * one.force, Random.Range(0.9f, 1.08f), 14f);
        }
        else if (s.door >= 0)
        {
            at = office.Doors[s.door].Threshold + Vector3.up * 1.3f;
            office.Doors[s.door].Strike(one.force);
        }
        if (fx != null) fx.Struck(at, one.force, s.place == Office.Place.Door);
    }

    /// <summary>Where a point behind the window is seen on it from the chair.</summary>
    Vector3 Through(OfficeGlass pane, Vector3 p)
    {
        if (eye == null) return p;
        var from = eye.transform.position;
        float across = Vector3.Dot(p - from, pane.Inward), to = Vector3.Dot(pane.Centre - from, pane.Inward);
        return Mathf.Abs(across) < 0.05f ? p : from + (p - from) * Mathf.Clamp(to / across, 0f, 2f);
    }

    void Moan(One one, float volume)
    {
        one.moanAt = Time.time + Random.Range(3.2f, 6.5f);
        one.body.Gape();
        bool first = one == ones[0];
        var clip = SoundBank.Any("CuredMoan");
        // The recorded ones are voices already; the synthesized whisper is slowed into one.
        OfficeAmbience.At(one.body.Mouth, clip != null ? clip : AnomalyAudio.Voice(seeds++ % 7, AnomalyAudio.VoiceStyle.Whisper), volume, (clip != null ? 1f : 0.55f) * (first ? 0.92f : 1.08f), 20f);
    }

    /// <summary>The first time one of them is seen close to, the operator's heart is heard.</summary>
    void Seen(One one)
    {
        if (one.stung || one.Spot.place < Office.Place.Glass || one.walking) return;
        var head = one.body.Mouth;
        var p = eye.WorldToViewportPoint(head);
        if (p.z < 0f || p.x < 0f || p.x > 1f || p.y < 0f || p.y > 1f || !HallStalker.Clear(eye.transform.position, head)) return;
        one.stung = true;
        OfficeAmbience.At(eye.transform.position, OfficeAudio.Heartbeat(), 0.55f);
    }

    void Shine(One one, float dt)
    {
        float want = one.walking || one.blinkAt > 0f && !one.leaving ? 0f : one.Spot.place switch { Office.Place.Glass => 1.5f, Office.Place.Door => 1f, Office.Place.Hall => 0.45f, _ => 0f };
        one.glow.intensity = Mathf.MoveTowards(one.glow.intensity, want, dt * 4f);
        one.glow.enabled = one.glow.intensity > 0.01f;
        if (!one.glow.enabled || eye == null) return;
        var head = one.body.Mouth;
        var from = head + Flat(eye.transform.position - head) * 0.8f + Vector3.down * 0.6f;
        one.glow.transform.SetPositionAndRotation(from, Quaternion.LookRotation(head - from));
    }
}
