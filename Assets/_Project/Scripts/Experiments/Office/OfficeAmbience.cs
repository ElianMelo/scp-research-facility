using System.Collections;
using UnityEngine;

/// <summary>
/// The control room as a place that is never quite empty. Under it all, the room's own tone and the
/// draught in the halls. Over that, things that happen when nobody is there to do them: steps that
/// go past the window under a stuttering lamp, a knock, pipes, a shutter shivering in its frame, a
/// music box running down in some room along the hall, a few words out of a dead loudspeaker. They
/// come more often the more disturbed the subject is and the darker the halls are. Loose things in
/// the room and the halls have moved a little whenever they are looked at again. The desk fan is
/// the operator's canary: it winds down when something is close.
/// </summary>
public class OfficeAmbience : MonoBehaviour
{
    [SerializeField] ExperimentController experiment;
    [SerializeField] Office office;
    [SerializeField] OperatorInteraction view;
    [SerializeField] HallStalker stalker;

    static OfficeAmbience current;
    readonly AudioSource[] voices = new AudioSource[14];
    int nextVoice;

    AudioSource room, wind, fanHum, breath;
    Camera eye;
    float nextEvent, nextLamp, nextShift, nextBeat;
    int lastEvent = -1;
    float fanSpeed = 1f, fanAngle;
    Vector3[] looseRest;
    Quaternion[] looseTurn;
    bool[] shifted;
    float[] unseen;

    public void Configure(ExperimentController e, Office o, OperatorInteraction v, HallStalker s) { experiment = e; office = o; view = v; stalker = s; }

    // ---------------------------------------------------------------- playing sounds

    /// <summary>A sound source set up like the rest of the room's: heard from where it is, fading over a distance.</summary>
    public static AudioSource Source(GameObject go, float spatial, float reach)
    {
        var a = AudioBuses.Route(go.AddComponent<AudioSource>(), AudioBus.Effects);
        a.playOnAwake = false;
        a.spatialBlend = spatial;
        a.dopplerLevel = 0f;
        a.rolloffMode = AudioRolloffMode.Linear;
        a.minDistance = 0.8f;
        a.maxDistance = reach;
        a.volume = 0f;
        return a;
    }

    /// <summary>Plays a sound once at a point in the world.</summary>
    public static void At(Vector3 point, AudioClip clip, float volume, float pitch = 1f, float reach = 18f)
    {
        if (current == null || clip == null) return;
        var v = current.voices[current.nextVoice];
        // The oldest voice is taken over, unless a free one turns up first.
        for (int i = 0; i < current.voices.Length; i++)
        {
            var candidate = current.voices[(current.nextVoice + i) % current.voices.Length];
            if (!candidate.isPlaying) { v = candidate; break; }
        }
        current.nextVoice = (current.nextVoice + 1) % current.voices.Length;
        v.transform.position = point;
        v.maxDistance = reach;
        v.pitch = pitch;
        v.volume = volume;
        v.clip = clip;
        v.Play();
    }

    AudioSource Bed(string name, Transform parent, float spatial, float reach, AudioClip clip)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var a = AudioBuses.Route(Source(go, spatial, reach), AudioBus.Ambience);
        a.loop = true;
        a.clip = clip;
        a.Play();
        return a;
    }

    // ---------------------------------------------------------------- setup

    void Awake()
    {
        current = this;
        for (int i = 0; i < voices.Length; i++)
        {
            var go = new GameObject("Voice" + i);
            go.transform.SetParent(transform, false);
            voices[i] = Source(go, 1f, 18f);
        }
    }

    void OnDestroy() { if (current == this) current = null; }

    IEnumerator Start()
    {
        if (view != null) eye = view.GetComponent<Camera>();
        if (office == null) yield break;
        nextEvent = Time.time + Random.Range(9f, 16f);
        nextLamp = Time.time + Random.Range(6f, 14f);
        nextShift = Time.time + 20f;
        var loose = office.LooseThings;
        looseRest = new Vector3[loose.Length];
        looseTurn = new Quaternion[loose.Length];
        shifted = new bool[loose.Length];
        unseen = new float[loose.Length];
        for (int i = 0; i < loose.Length; i++)
            if (loose[i].thing != null) { looseRest[i] = loose[i].thing.position; looseTurn[i] = loose[i].thing.rotation; }

        // The beds are long: made one a frame, so the room doesn't stall as it opens.
        room = Bed("Audio_Room", transform, 0f, 10f, OfficeAudio.RoomTone());
        yield return null;
        wind = Bed("Audio_Halls", transform, 0.35f, 30f, OfficeAudio.HallWind());
        if (office.Panes.Length > 0) wind.transform.position = office.Panes[0].Centre - office.Panes[0].Inward * 2f;
        yield return null;
        if (office.Fan != null) { fanHum = Bed("Audio_Fan", office.Fan, 1f, 5f, OfficeAudio.Fan()); fanHum.transform.localPosition = Vector3.zero; }
        yield return null;
        breath = Bed("Audio_Breath", transform, 1f, 5f, OfficeAudio.Breathing());
        foreach (var warm in new System.Func<AudioClip>[] { OfficeAudio.Heartbeat, () => OfficeAudio.Groan(0), () => OfficeAudio.Groan(1), OfficeAudio.ShutterSlam, OfficeAudio.MusicBox })
        {
            yield return null;
            warm();
        }
    }

    // ---------------------------------------------------------------- running

    void Update()
    {
        if (office == null || room == null) return;
        float t = Time.time, dt = Time.deltaTime;
        var director = experiment != null ? experiment.Interference : null;
        bool lost = director != null && director.Lost;
        float near = stalker != null ? stalker.Nearness : 0f;
        float unrest = Mathf.Clamp01((experiment != null ? experiment.Agitation * 0.6f : 0f) + (office.HallsDark ? 0.3f : 0f) + (director != null ? director.Severity * 0.5f : 0f));

        Fade(room, lost ? 0f : 0.34f, dt);
        // Something near, and the halls hold their breath.
        Fade(wind, lost ? 0f : (0.2f + 0.3f * unrest) * (1f - 0.8f * near), dt);
        if (breath != null)
        {
            if (stalker != null && near > 0.3f) breath.transform.position = stalker.HeadPoint;
            Fade(breath, stalker != null && stalker.Breathes && !lost ? Mathf.InverseLerp(0.3f, 1f, near) * 0.8f : 0f, dt);
        }
        if (view != null) view.Fear = Mathf.Max(near, director != null ? director.Severity * 0.7f : 0f);
        if (near > 0.45f && t >= nextBeat && !lost && (director == null || director.Active != Anomaly.Examination)) // there the heart is its own
        {
            nextBeat = t + Mathf.Lerp(1.15f, 0.62f, near);
            if (eye != null) At(eye.transform.position, OfficeAudio.Heartbeat(), 0.25f + 0.45f * near);
        }
        SpinFan(near, lost, dt);
        if (lost || FacilityUi.ModalOpen) return;

        if (t >= nextLamp && office.Lamps.Length > 0)
        {
            nextLamp = t + Mathf.Lerp(17f, 6f, unrest) * Random.Range(0.5f, 1.5f);
            office.Lamps[Random.Range(0, office.Lamps.Length)].Flicker(Random.Range(0.2f, 1.1f), 0.6f);
        }
        if (t >= nextEvent)
        {
            nextEvent = t + Mathf.Lerp(24f, 9f, unrest) * Random.Range(0.6f, 1.4f);
            if (near < 0.3f) Happen(unrest);
        }
        ShiftThings(dt);
    }

    static void Fade(AudioSource a, float volume, float dt)
    {
        if (a != null) a.volume = Mathf.MoveTowards(a.volume, volume, dt * 0.5f);
    }

    void SpinFan(float near, bool lost, float dt)
    {
        if (office.Fan == null) return;
        // Dragged to a stop, and slow to pick up again.
        float want = lost ? 0f : near > 0.4f ? 0.06f : 1f;
        fanSpeed = Mathf.MoveTowards(fanSpeed, want, dt * (want < fanSpeed ? 0.55f : 0.3f));
        fanAngle += fanSpeed * 1300f * dt;
        office.Fan.localRotation = Quaternion.Euler(0f, 0f, fanAngle);
        if (fanHum != null) { fanHum.volume = 0.3f * fanSpeed; fanHum.pitch = 0.25f + 0.75f * fanSpeed; }
    }

    // ---------------------------------------------------------------- things that happen

    Vector3 HallPoint()
    {
        if (office.Routes.Length == 0) return transform.position + Vector3.forward * 6f;
        var route = office.Routes[Random.Range(0, office.Routes.Length)];
        return route.spots[Random.Range(0, Mathf.Max(1, route.spots.Length - 1))].point + Vector3.up;
    }

    void Happen(float unrest)
    {
        int pick;
        do pick = Random.Range(0, 9); while (pick == lastEvent);
        lastEvent = pick;
        switch (pick)
        {
            case 0:
            case 1:
                StartCoroutine(Passing());
                break;
            case 2:
                // Once things are bad enough, what comes down the halls is not always the building.
                var scream = unrest > 0.35f && Random.value < 0.45f ? SoundBank.Any("FarScream") : null;
                if (scream != null)
                {
                    At(HallPoint(), scream, 0.4f, Random.Range(0.92f, 1.03f), 30f);
                    office.FlickerHalls(0.8f, 0.5f);
                    break;
                }
                At(HallPoint(), OfficeAudio.Groan(Random.Range(0, 4)), Random.Range(0.35f, 0.7f), Random.Range(0.8f, 1.1f), 26f);
                foreach (var pane in office.Panes) pane.Rattle(0.12f);
                break;
            case 3:
                At(HallPoint() + Vector3.up * 1.2f, OfficeAudio.Pipe(Random.Range(0, 6)), 0.5f, Random.Range(0.75f, 1.05f), 24f);
                break;
            case 4:
                // Somebody knocks, and there is nobody at the door.
                if (office.Doors.Length > 0)
                {
                    var door = office.Doors[Random.Range(0, office.Doors.Length)];
                    if (unrest > 0.35f) door.Strike(0.35f);
                    else At(door.Threshold + Vector3.up * 1.3f, OfficeAudio.Knock(Random.Range(0, 3)), 0.6f);
                }
                break;
            case 5:
                At(HallPoint(), OfficeAudio.MusicBox(), 0.3f, Random.Range(0.82f, 0.94f), 24f);
                break;
            case 6:
                At(HallPoint() + Vector3.up * 1.4f, AnomalyAudio.Static(), 0.22f, 0.8f, 22f);
                StartCoroutine(Later(0.45f, () => At(HallPoint() + Vector3.up * 1.4f, AnomalyAudio.Voice(Random.Range(0, 7), unrest > 0.5f ? AnomalyAudio.VoiceStyle.Mimic : AnomalyAudio.VoiceStyle.Doctor), 0.3f, 0.78f, 22f)));
                break;
            case 7:
                // Right behind the chair.
                At(office.Behind + Vector3.up * 1.25f, unrest > 0.3f ? AnomalyAudio.Voice(Random.Range(0, 7), AnomalyAudio.VoiceStyle.Whisper) : OfficeAudio.Scrape(Random.Range(0, 3)), 0.35f, 0.9f, 6f);
                break;
            default:
                if (office.Strikes.Length > 0) At(office.Strikes[Random.Range(0, office.Strikes.Length)], AnomalyAudio.Thud(Random.Range(0, 5)), 0.3f, Random.Range(0.7f, 0.95f), 12f);
                foreach (var lamp in office.Lamps) lamp.Push(Random.Range(-14f, 14f));
                break;
        }
    }

    static IEnumerator Later(float seconds, System.Action act)
    {
        yield return new WaitForSeconds(seconds);
        act();
    }

    /// <summary>Steps go down the hall past the window, each lamp stuttering as they reach it. Nobody.</summary>
    IEnumerator Passing()
    {
        if (office.Routes.Length == 0) yield break;
        var route = office.Routes[Random.Range(0, office.Routes.Length)].spots;
        if (route.Length < 2) yield break;
        bool coming = Random.value < 0.6f;
        int kind = experiment != null && experiment.Profile.Id == SubjectId.Scp939 ? 1 : experiment != null && experiment.Profile.Id == SubjectId.Scp106 ? 2 : 0;
        int seed = 0;
        for (int leg = 0; leg < route.Length - 1; leg++)
        {
            var a = route[coming ? leg : route.Length - 1 - leg].point;
            var b = route[coming ? leg + 1 : route.Length - 2 - leg].point;
            float length = Vector3.Distance(a, b);
            for (float d = 0f; d < length; d += 0.72f)
            {
                var at = Vector3.Lerp(a, b, d / length);
                At(at, OfficeAudio.Step(kind, seed++ % 4), 0.42f, Random.Range(0.92f, 1.06f), 14f);
                foreach (var lamp in office.Lamps)
                    if (Vector3.ProjectOnPlane(lamp.Point - at, Vector3.up).sqrMagnitude < 1.4f) { lamp.Flicker(0.5f, 0.8f); lamp.Push(20f); }
                yield return new WaitForSeconds(Random.Range(0.5f, 0.6f));
                if (stalker != null && stalker.Out) yield break;
            }
        }
    }

    /// <summary>Moves one loose thing once it has been out of sight a while.</summary>
    /// <summary>Something else has the loose things now (RoomRise), and puts them back itself.</summary>
    public static bool Adrift { get; set; }

    void ShiftThings(float dt)
    {
        if (Adrift) return;
        var loose = office.LooseThings;
        for (int i = 0; i < loose.Length; i++)
        {
            if (loose[i].thing == null) continue;
            unseen[i] = Sees(looseRest[i] + Vector3.up * 0.5f, 0.12f) ? 0f : unseen[i] + dt;
        }
        if (Time.time < nextShift) return;
        nextShift = Time.time + Random.Range(16f, 38f);
        int pick = loose.Length > 0 ? Random.Range(0, loose.Length) : -1;
        if (pick < 0 || loose[pick].thing == null || unseen[pick] < 4f) return;
        shifted[pick] = !shifted[pick];
        loose[pick].thing.SetPositionAndRotation(looseRest[pick] + (shifted[pick] ? loose[pick].shift : Vector3.zero),
            Quaternion.Euler(0f, shifted[pick] ? loose[pick].turn : 0f, 0f) * looseTurn[pick]);
        if (Random.value < 0.6f) At(looseRest[pick], OfficeAudio.Scrape(Random.Range(0, 3)), 0.4f, 1f, 9f);
    }

    /// <summary>The same for whoever has no ambience at hand; no, when there is none.</summary>
    public static bool InView(Vector3 point, float margin = 0f) => current != null && current.Sees(point, margin);

    /// <summary>Whether a point is in the operator's view (not whether anything is in the way).</summary>
    public bool Sees(Vector3 point, float margin = 0f)
    {
        if (eye == null) return false;
        var p = eye.WorldToViewportPoint(point);
        return p.z > 0f && p.x > -margin && p.x < 1f + margin && p.y > -margin && p.y < 1f + margin;
    }
}
