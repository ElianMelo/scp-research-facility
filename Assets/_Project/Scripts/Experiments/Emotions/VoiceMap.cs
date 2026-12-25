using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// What a voice is to a subject: a phrase and the tone it is said in, together. Every voice is a point on one plane. The
/// phrase says where on it that begins, and each fader of the tone board draws it another way, further the higher it stands
/// (the tones lie round the plane like the hours of a clock, and what is mixed ends up in between). Which emotion a point
/// brings out is the subject's own: its fields (EmotionCatalog, By and Said), of which the nearest one counts. So the same
/// phrase in another tone is another thing to it, the same tone in another phrase too, and half of a tone is not a weaker
/// whole one but somewhere else on the way. The subject's sheet draws the plane (VoiceChart).
/// </summary>
public static class VoiceMap
{
    /// <summary>The tones, in the order of the board's faders. The first one is the plain voice: it thins the others.</summary>
    public const int Neutral = 0, Fear = 1, Sadness = 2, Anger = 3, Joy = 4, Despair = 5, Tones = 6, Phrases = 5;
    public static readonly string[] ToneNames = { "NEUTRAL", "FEAR", "SADNESS", "ANGER", "JOY", "DESPAIR" };

    /// <summary>How far a tone at full draws a voice, and how far out the plane is of any use.</summary>
    public const float Reach = 0.85f, Rim = 1.27f;
    const float Off = 0.42f;

    // Degrees, anticlockwise from the right. A phrase lies between two tones, never along one.
    static readonly float[] Lies = { 0f, 306f, 234f, 162f, 18f, 90f };
    static readonly float[] Begins = { 354f, 210f, 66f, 282f, 138f };

    static Vector2 On(float degrees) => new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));

    /// <summary>Which way a tone draws a voice.</summary>
    public static Vector2 Way(int tone) => tone == Neutral ? Vector2.zero : On(Lies[tone]);
    /// <summary>Where a phrase is when it is said in a plain voice.</summary>
    public static Vector2 Phrase(int phrase) => On(Begins[phrase]) * Off;

    /// <summary>
    /// How much of each tone is in the voice: the faders beside one another. All of them together are never more than one
    /// voice, and what they leave over is the plain one.
    /// </summary>
    public static float[] Shares(IReadOnlyList<float> faders)
    {
        float all = 0f, toned = 0f;
        for (int i = 0; i < Tones; i++) all += faders[i];
        var shares = new float[Tones];
        for (int i = 1; i < Tones; i++) toned += shares[i] = faders[i] / Mathf.Max(1f, all);
        shares[Neutral] = 1f - toned;
        return shares;
    }

    /// <summary>How loud it is: with next to nothing on the faders, next to nothing is heard.</summary>
    public static float Loudness(IReadOnlyList<float> faders)
    {
        float all = 0f;
        for (int i = 0; i < Tones; i++) all += faders[i];
        return Mathf.Clamp01(all);
    }

    /// <summary>How far, and which way, a tone draws whatever is said in it.</summary>
    public static Vector2 Tone(IReadOnlyList<float> shares)
    {
        var to = Vector2.zero;
        for (int i = 1; i < Tones; i++) to += Way(i) * shares[i];
        return to * Reach;
    }

    public static Vector2 At(int phrase, IReadOnlyList<float> shares) => Phrase(phrase) + Tone(shares);

    /// <summary>What a subject answers to a voice with: the field of its own that it falls in.</summary>
    public static Elicitation Field(SubjectProfile subject, Vector2 at) => Field(Fields(subject), at);

    public static Elicitation Field(IReadOnlyList<Elicitation> fields, Vector2 at)
    {
        Elicitation nearest = null;
        float least = float.MaxValue;
        foreach (var f in fields)
        {
            float d = (f.At.Value - at).sqrMagnitude;
            if (d < least) { least = d; nearest = f; }
        }
        return nearest;
    }

    /// <summary>All of a subject's fields.</summary>
    public static List<Elicitation> Fields(SubjectProfile subject) => subject.Emotions.SelectMany(r => r.Elicitations).Where(e => e.At.HasValue).ToList();

    /// <summary>
    /// Steps of the carrier by which a tone bends a voice, for a subject that hears nothing but the pitch: fright and joy lift
    /// it, sorrow lets it drop, a shout is deep and a scream is high.
    /// </summary>
    public static float Bend(IReadOnlyList<float> shares) => shares[Fear] + shares[Joy] - shares[Sadness] - 2f * shares[Anger] + 2f * shares[Despair];

    // ---------------------------------------------------------------- what it is called

    // By the lower and the higher tone, each from FEAR on.
    static readonly Dictionary<(int, int), string> Pairs = new Dictionary<(int, int), string>
    {
        [(Fear, Sadness)] = "FORLORN", [(Fear, Anger)] = "CORNERED", [(Fear, Joy)] = "NERVOUS", [(Fear, Despair)] = "TERRIFIED", [(Sadness, Anger)] = "BITTER",
        [(Sadness, Joy)] = "WISTFUL", [(Sadness, Despair)] = "HOPELESS", [(Anger, Joy)] = "MOCKING", [(Anger, Despair)] = "FURIOUS", [(Joy, Despair)] = "HYSTERICAL",
    };

    /// <summary>The tones that can be made out in a voice, the strongest first.</summary>
    public static List<int> Heard(IReadOnlyList<float> shares)
    {
        float most = 0f;
        for (int i = 1; i < Tones; i++) most = Mathf.Max(most, shares[i]);
        return Enumerable.Range(1, Tones - 1).Where(i => shares[i] >= 0.12f && shares[i] >= most * 0.4f).OrderByDescending(i => shares[i]).ToList();
    }

    /// <summary>What the mix sounds like, in English: ANGER, or MOCKING for anger and joy at once.</summary>
    public static string Called(IReadOnlyList<float> shares)
    {
        var heard = Heard(shares);
        return heard.Count switch
        {
            0 => ToneNames[Neutral],
            1 => ToneNames[heard[0]],
            2 => Pairs[(Mathf.Min(heard[0], heard[1]), Mathf.Max(heard[0], heard[1]))],
            _ => "BROKEN",
        };
    }

    /// <summary>What was said, short enough to be saved: the phrase, and the tones in it ("0/43" is a mocking hello).</summary>
    public static string Note(int phrase, IReadOnlyList<float> shares) => $"{phrase}/{string.Concat(Heard(shares))}";

    /// <summary>The same as it is written down, in the player's language: "HELLO?" + JOY + ANGER.</summary>
    public static string Written(string note)
    {
        if (string.IsNullOrEmpty(note) || note.Length < 2 || note[0] < '0' || note[0] >= '0' + Phrases) return null;
        string said = Loc.T(EmotionCatalog.Name(Stimulus.SaidHello + (note[0] - '0')));
        for (int i = 2; i < note.Length; i++) if (note[i] > '0' && note[i] < '0' + Tones) said += " + " + Loc.T(ToneNames[note[i] - '0']);
        return said;
    }
}
