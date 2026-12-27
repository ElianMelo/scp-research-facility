using System.Collections;
using UnityEngine;
using float4 = Unity.Mathematics.float4;

/// <summary>
/// SCP-049, "The Plague Doctor". It is courteous, it believes it is curing people, and it is sentient: it has been watching the
/// operator for as long as they have been watching it. So what it does with them goes with the experiment that it broke out of,
/// and no two of these begin alike, go alike or end alike:
///   Thermal       the cure (Ending049.Cure). A consultation at the desk, its hand, its table, and they get up again and go with it.
///   Phonetic      the interview (Ending049.Interview). It answers through the monitor, asks after their health, and is behind them.
///                 One touch, and that is all: nobody comes for three hours. (So it was with the researcher in its file.)
///   Radiological  the ward (Ending049.Ward). It doesn't lift a hand. Its patients come up the dark hall, and it looks on and writes.
///   Chemical      the trial (Ending049.Trial). It has always wanted test subjects of its own. They wake in the chamber.
/// The way in which containment was lost (Manner) decides how it speaks to them in each: whether it calls as a doctor calls, has had
/// enough, has been standing there all along, or comes with its other patients.
/// (Its own words here are the game's, and so are the scenes. Game additions: that the dead still see a little of it, that they
/// are as cold as the room they stand in, and that it knows its way round a desk.)
/// </summary>
public sealed partial class Ending049 : Ending
{
    const string Evening = "G UH D IY1 V N IH NG , D AA1 K T ER .";
    const string Unwell = "Y UW D OW1 N T L UH K S OW1 V EH R IY W EH1 L .";
    const string Smell = "HH AH1 SH . AY K AE N S IY1 IH T IH N Y AO R AY1 Z .";
    const string Pestilence = "P EH1 S T IH L EH N S .";
    const string Afraid = "D UW N AA1 T B IY AX F R EY1 D .";
    const string Still = "B IY S T IH1 L . Y UW AA R AO1 L R AY1 T .";
    const string ThereItIs = "AA1 . DH EH1 R IH T IH Z .";
    const string Cured = "Y UW AA R K Y UH1 R D .";

    static AudioClip Voice(string take, string line, float echo = 0.25f) => EndingVoice.Say(EndingVoice.Who.Doctor, take, line, echo);

    /// <summary>Something it says: a recording, and under the picture exactly what is said in it.</summary>
    readonly struct Line
    {
        public readonly AudioClip clip;
        public readonly string words;
        /// <summary>Seconds. Without its recording, about as long as it would take to say.</summary>
        public readonly float Length;

        public Line(AudioClip clip, string words)
        {
            (this.clip, this.words) = (clip, words);
            int said = words.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries).Length, stops = (words.Length - words.Replace("   ", "").Length) / 3;
            // (The recording goes on for a second after the last word: that is the room.)
            Length = clip != null ? Mathf.Max(0.4f, clip.length - 1f) : 0.5f + 0.36f * said + 0.7f * stops;
        }
    }

    static Line Spoken(string key, string words) => new Line(SoundBank.Take("Line049" + key), words);

    void Says(in Line line, Vector3? at = null, float volume = 0.85f) => Say(line.clip, line.words, volume, at ?? doctor.Head, 1f, line.clip != null ? 0.1f : line.Length - 0.8f);

    // ---------------------------------------------------------------- what there was

    public enum Manner
    {
        /// <summary>The Diagnosis, or anything that isn't its own: it has been asking after their health for a while.</summary>
        Called,
        /// <summary>Agitation at 100 %: it has had enough.</summary>
        Patience,
        /// <summary>The Examination: it has been standing over them all the time.</summary>
        Examined,
        /// <summary>The Cured: it isn't alone.</summary>
        Rounds,
    }

    /// <summary>For the O5 Override and for trying it: what the next one is lost to, whatever it was. Null: as it was.</summary>
    public static Manner? LostTo;

    Manner manner;
    string about;

    static Manner Outcome(string cause)
    {
        if (cause == ContainmentInterference.OutOfHand) return Manner.Patience;
        bool To(Anomaly a) => cause != null && cause.EndsWith(AnomalyInfo.Of(a).Title);
        return To(Anomaly.Examination) ? Manner.Examined : To(Anomaly.TheCured) ? Manner.Rounds : Manner.Called;
    }

    /// <summary>What there was, made out once: when the scene begins, or when it was left before that.</summary>
    void Recall()
    {
        if (about != null) return;
        about = OutOf ?? StolenVoices.About(experiment);
        manner = LostTo ?? Outcome(cause);
    }

    // ---------------------------------------------------------------- the scene

    // Who is in it, and where: the door it comes by, where the operator ends up standing (their eyes) and where it stands to them.
    EndingActor doctor;
    Way way;
    Vector3 toDoor, stood, facing, close;
    Light candle, glow, edge;

    protected override IEnumerator Story()
    {
        Recall();
        doctor = Actor();
        doctor.Shown = false;
        // It is not in there any more, or only when the scene has it there.
        experiment.Subject.gameObject.SetActive(false);
        yield return about switch
        {
            StolenVoices.Phonetic => Interview(),
            StolenVoices.Rays => Ward(),
            StolenVoices.Gas => Trial(),
            _ => Cure(),
        };
        hands?.Release();
        Veins = Shaking = 0f;
        Under(null, 0f);
    }

    /// <summary>The lamps that go with it in the control room: at the door it comes by, on the desk, and what the hall leaves on its shoulders.</summary>
    void Lamps(Color hall)
    {
        candle = Lamp("Door", way.In(0.75f) + Vector3.up * 2.15f, hall, 3.4f, 1.5f, OnlyThem | Room, way.In(-0.1f) + Vector3.up * 0.9f, 95f);
        // The desk's own light, on whoever comes up to it: enough to see the folds of its clothes by, and that there is a face in the hood.
        glow = Lamp("Desk", Monitor + Vector3.up * 0.15f, new Color(0.66f, 0.82f, 0.68f), 3.2f, 0f, OnlyThem);
        // And what the hall leaves on its shoulders and its hood, from behind.
        edge = Lamp("Edge", way.In(0.2f) + Vector3.up * 2.1f, new Color(0.62f, 0.74f, 0.9f), 2.6f, 0f, OnlyThem);
    }

    /// <summary>The lamps on it, from the operator's side and from behind. much: how strongly.</summary>
    void Lit(float much)
    {
        glow.intensity = DeskLight * much;
        edge.transform.position = doctor.At - doctor.Forward * 0.55f + Vector3.up * 2.15f - Vector3.Cross(Vector3.up, doctor.Forward) * 0.35f;
        edge.intensity = EdgeLight * much;
        doctor.EyeLight = Mathf.Lerp(0.36f, 1f, Mathf.InverseLerp(1.1f, 3f, Vector3.Distance(eye, doctor.Head)));
    }

    /// <summary>How strongly the desk's light falls on it.</summary>
    const float DeskLight = 0.8f;

    const float EdgeLight = 1.6f;

    // ---------------------------------------------------------------- what its hands and its body do

    /// <summary>It stands and breathes, and from t = 0 on it bows, a hand on its heart: down in a second, held, and up again.</summary>
    static void Bow(EndingActor doctor, float t, float degrees)
    {
        float down = Smooth(0.35f, 1.5f, t) * (1f - Smooth(1.95f, 3.2f, t));
        doctor.Live(1f - down);
        doctor.Stoop(degrees * down);
        OnHeart(doctor, Goes(0f, 1.05f, t) * (1f - Goes(2.2f, 3.4f, t)));
    }

    /// <summary>A hand laid flat on the left of its own chest, the elbow out.</summary>
    static void OnHeart(EndingActor doctor, float hand)
    {
        if (doctor.Arms == null || hand <= 0f) return;
        var side = Vector3.Cross(Vector3.up, doctor.Forward);
        var chest = doctor.Chest;
        var (up, ahead) = (chest.up, chest.ahead);
        doctor.Arms.Reach(true, chest.at + ahead * 0.17f - side * 0.035f + up * 0.02f, (-side * 0.86f + up * 0.45f + ahead * 0.12f).normalized, (-ahead - side * 0.1f).normalized,
            HandPose.Flat, hand, 0.75f);
    }

    /// <summary>Laid on them without a thought.</summary>
    static readonly HandPose Rests = new HandPose(new float4(16, 22, 13, -9), new float4(18, 26, 15, 0), new float4(21, 30, 18, 16), new float4(22, 32, 19, 26), new float4(-12, 34, 40, 14), 10, 0.7f);

    /// <summary>The first fingers bent across a wrist with their pads on it, the thumb under it.</summary>
    static readonly HandPose Counts = new HandPose(new float4(30, 34, 20, -4), new float4(27, 34, 20, 0), new float4(31, 38, 22, 14), new float4(40, 46, 28, 24), new float4(-30, 29, 26, 9), 16, 0.9f);

    /// <summary>Laid to somebody's face: a little hollow, the fingers side by side.</summary>
    static readonly HandPose Cups = new HandPose(new float4(10, 12, 7, -17), new float4(10, 13, 7, 0), new float4(12, 15, 9, 21), new float4(14, 18, 10, 37), new float4(-14, 40, 34, 12), 9, 0.9f);

    /// <summary>One finger upright before the mouth, the others shut.</summary>
    static readonly HandPose Hush = new HandPose(new float4(5, 7, 4, -3), new float4(77, 92, 57, 0), new float4(80, 97, 62, 12), new float4(78, 95, 59, 20), new float4(-21, 42, 52, 23), 36, 1f);

    // The operator's own hands (thumb, index, middle, ring, little: three joints each; then the thumb's swing, and each finger towards the little one: HandSkeleton).

    /// <summary>Held out, palm up, with nothing asked of the fingers: each lies a little more shut than the one before.</summary>
    static readonly float[] Slack = { -4, 18, 14, /**/ 18, 27, 15, /**/ 25, 34, 18, /**/ 31, 39, 20, /**/ 34, 41, 22, /**/ 22, /**/ 4, 1, -3, -7 };
    /// <summary>The same, drawn in as if by a string.</summary>
    static readonly float[] Shuts_ = { -22, 34, 28, /**/ 46, 62, 30, /**/ 56, 70, 34, /**/ 60, 72, 36, /**/ 58, 70, 36, /**/ 48, /**/ 3, 1, -2, -5 };
    /// <summary>Lying there like something that somebody has put down.</summary>
    static readonly float[] Limp = { -12, 22, 15, /**/ 22, 30, 16, /**/ 27, 37, 19, /**/ 30, 40, 21, /**/ 31, 40, 22, /**/ 30, /**/ 3, 1, -2, -5 };
    /// <summary>Flat on something, with weight on it.</summary>
    static readonly float[] Presses_ = { 2, 6, 4, /**/ 5, 9, 4, /**/ 6, 10, 5, /**/ 7, 11, 5, /**/ 9, 13, 6, /**/ 6, /**/ 1, 0, -2, -4 };
    /// <summary>Their weight on them: the fingers a little apart, their ends pressed down.</summary>
    static readonly float[] Bears = { -4, 8, 6, /**/ 0, 9, 3, /**/ 1, 10, 3, /**/ 2, 11, 4, /**/ 4, 13, 5, /**/ -4, /**/ -1, 0, 0, 0 };
    /// <summary>Shut, to strike with.</summary>
    static readonly float[] Shut = { -35, 50, 45, /**/ 88, 96, 40, /**/ 92, 98, 42, /**/ 92, 98, 42, /**/ 90, 94, 40, /**/ 70, /**/ 4, 1, -2, -5 };

    /// <summary>The way from them to it, and their right (which is its left).</summary>
    Vector3 Ahead => Vector3.ProjectOnPlane(doctor.Head - eye, Vector3.up).normalized;

    Vector3 Aside => Vector3.Cross(Vector3.up, Ahead);

    void Puts(bool right, Vector3 point, Vector3 along, Vector3 palm, in HandPose shape, float weight, float elbow = 0.45f)
    {
        if (doctor.Arms != null) doctor.Arms.Reach(right, point, along.normalized, palm.normalized, shape, weight, elbow);
        else doctor.Reach(right, point, weight, along.normalized);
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

    // ---------------------------------------------------------------- the operator

    /// <summary>It is done: there is nothing to be heard at all, and their sight goes.</summary>
    void Dies(float t, float at)
    {
        if (At(at))
        {
            Quiet();
            World(0f, 30f);
            Muffle(0.85f);
            Under(EndingAudio.Ring(), 0.12f);
            Beat(0.9f, 0.7f);
        }
        if (t < at) return;
        heartRate = breathRate = 0f;
        fade = Mathf.Max(fade, Smooth(at, at + 0.65f, t) * 0.75f);
        tunnel = 0.16f + 0.3f * Smooth(at, at + 1.05f, t);
        blur = Mathf.Max(blur, 0.35f * Smooth(at + 0.05f, at + 1.15f, t));
    }

    /// <summary>What dead eyes see: hardly any colour, and nothing sharp.</summary>
    void Deadened(float t)
    {
        lids = 1f - Smooth(0.2f, 1.6f, t) * 0.88f;
        veil = 0.9f;
        fade = 0.25f;
        blur = 0.5f - 0.32f * Smooth(1.5f, 4f, t);
        twice = 0.75f - 0.45f * Smooth(1.5f, 5f, t);
        tunnel = 0.18f;
        unsteady = 0.7f;
        Shaking = 0.25f;
    }

    void Fogs(Vector3 at, Vector3 to, float size) => Puff(at, to, size, 1.9f, new Color(0.80f, 0.88f, 1f, 0.13f));

    // ---------------------------------------------------------------- the file on it

    protected override (string, string, string[]) File
    {
        get
        {
            Recall();
            return about switch
            {
                StolenVoices.Phonetic => ("049-17", "DECEASED", new[]
                {
                    "Found at the desk three hours later, with the interview still open. No pulse, and no injury. Nobody had asked where they were.", "",
                    manner switch
                    {
                        Manner.Patience => "The body had not been operated on. SCP-049 says that it was not worth the trouble.",
                        Manner.Examined => "The body had not been operated on. SCP-049 says that there was nothing to be found, and that it had looked.",
                        Manner.Rounds => "The body had not been operated on. SCP-049 says that it has patients enough.",
                        _ => "The body had not been operated on. SCP-049 says that there was no need: the patient was well again.",
                    }, "",
                    "SCP-049 was in its chamber, with its hands folded. It asked who would be coming to finish the interview.",
                }),
                StolenVoices.Rays => ("049-17", "REDESIGNATED SCP-049-2", new[]
                {
                    "The infrared cameras reported one person in the control room, and three hours later nobody. Eight were standing in it.", "",
                    "Both eyes had been taken out, cleaned, and put back. It turns its head after any light.", "",
                    manner switch
                    {
                        Manner.Patience => "SCP-049 did not touch the operator. Its journal says who did, by name, and how well they did it.",
                        Manner.Examined => "SCP-049 did not touch the operator. It says that it had been in the room all along, and that nobody had asked.",
                        Manner.Rounds => "SCP-049 did not touch the operator. It says that a doctor should let his assistants learn.",
                        _ => "SCP-049 did not touch the operator. It had been writing in its journal, and asked for some light to finish the page.",
                    },
                }),
                StolenVoices.Gas => ("049-17", "DECEASED", new[]
                {
                    "Found in the test chamber, on the floor under the camera. The hatch had been locked from the desk.", "",
                    "SCP-049 had kept a record of the trial, in a neat hand: six agents, how much of each, and what the subject said.", "",
                    manner switch
                    {
                        Manner.Patience => "It is headed TRIAL 1. SCP-049 says that it had been very patient while it was the other way about.",
                        Manner.Examined => "It is headed TRIAL 1. SCP-049 says that one learns so much more from the inside.",
                        Manner.Rounds => "It is headed TRIAL 1. The one before it has no number: SCP-049 calls it a rehearsal.",
                        _ => "It is headed TRIAL 1, of thirty. SCP-049 has asked for twenty-nine more, in good health if possible.",
                    },
                }),
                _ => ("049-17", "REDESIGNATED SCP-049-2", new[]
                {
                    manner == Manner.Examined ? "Found at the desk three hours later, facing the monitor. The monitor was off. No pulse."
                        : "Not found at the desk. Seen three hours later in the hall, walking, with two others.", "",
                    about == StolenVoices.Cold ? "The body is at four degrees, and does not get any warmer. It had been covered with a blanket."
                        : about == StolenVoices.Hot ? "There was hardly any blood left in it. The rest was in a basin under the chair, with a clean cloth over it."
                        : "It did not answer to its name. The incisions had been closed with great care.", "",
                    manner switch
                    {
                        Manner.Examined => "SCP-049 was still there, making notes. It says that it has seldom had so patient a patient.",
                        Manner.Called => "SCP-049 went back to its cell when asked and washed its hands. It says that the operation was a success, and that it is sorry they were not friends for longer.",
                        _ => "The door of the control room had been closed after them. SCP-049 went back to its cell when asked and washed its hands.",
                    },
                }),
            };
        }
    }
}
