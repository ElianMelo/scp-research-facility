using System.Collections.Generic;
using UnityEngine;

/// <summary>What a subject can be brought to feel by the experiment.</summary>
public enum Emotion { Happiness, Sadness, Fear, Anger, Surprise, Disgust }

/// <summary>
/// What an emotion multiplies while it lasts. A new one (a second currency, say) is a value here, its
/// column in EmotionCatalog.Metrics, a figure in each Response, and one SubjectEmotions.Scale where the
/// game works it out: the file's table, the run report and the terminal follow by themselves.
/// </summary>
public enum EmotionMetric
{
    /// <summary>The research data a session gathers, and so the knowledge it earns.</summary>
    Knowledge,
    /// <summary>How fast the subject stirs, and how readily it reaches into the control room.</summary>
    Aggression,
    /// <summary>How fast the desk's power drains.</summary>
    Power,
}

/// <summary>What brings an emotion on in one protocol's chamber: something the operator can choose at that desk.</summary>
public sealed class Elicitation
{
    public readonly Protocol Protocol;
    public readonly Stimulus Stimulus;

    /// <summary>For a voice: the middle of the field that it falls in (VoiceMap), and the tone of the one that it is named after.</summary>
    public readonly Vector2? At;
    public readonly int Tone;
    /// <summary>What a first sight of it is worth beside the others: something found by mixing tones is one of many.</summary>
    public readonly float Worth = 1f;

    public Elicitation(Protocol protocol, Stimulus stimulus) { Protocol = protocol; Stimulus = stimulus; }

    /// <summary>A field of voices, named after a phrase, and the tone that takes it there from where it is in a plain voice.</summary>
    public Elicitation(Stimulus phrase, int tone, Vector2 at) : this(Protocol.Phonetic, phrase)
    {
        Tone = tone; At = at;
        // All the tones are there from the first run, so that these can all be had at once.
        if (tone != VoiceMap.Neutral) Worth = 0.25f;
    }

    /// <summary>As the file writes it down: "COLD ON TARGET". Always in English: it is saved under that.</summary>
    public string Caption => Tone == VoiceMap.Neutral ? EmotionCatalog.Name(Stimulus) : $"{EmotionCatalog.Name(Stimulus)} + {VoiceMap.ToneNames[Tone]}";
    /// <summary>The same in the player's language, for a terminal or a file.</summary>
    public string Written => Tone == VoiceMap.Neutral ? Loc.T(Caption) : $"{Loc.T(EmotionCatalog.Name(Stimulus))} + {Loc.T(VoiceMap.ToneNames[Tone])}";
}

/// <summary>One subject's one emotion: what brings it on, what it does to the run, and what is seen of it.</summary>
public sealed class Response
{
    public Emotion Emotion;
    /// <summary>
    /// What it multiplies each metric by, by EmotionMetric: at first, with its figures unknown to the
    /// operator, and once the emotion is confirmed on file, which always serves the operator better.
    /// </summary>
    public float[] Observed, Confirmed;
    /// <summary>Logged as it takes hold: what the camera or the instruments show. {0} is the subject's designation.</summary>
    public string Line;
    /// <summary>What it does with its body as it takes hold (Animator states).</summary>
    public string[] Plays;
    public readonly List<Elicitation> Elicitations = new List<Elicitation>();

    public float Of(EmotionMetric metric, bool confirmed) => (confirmed ? Confirmed : Observed)[(int)metric];

    /// <summary>Adds what brings it on in a chamber.</summary>
    public Response By(Protocol protocol, Stimulus stimulus)
    {
        // A phrase in a plain voice is a voice like any other.
        bool said = stimulus >= Stimulus.SaidHello && stimulus <= Stimulus.SaidWant;
        Elicitations.Add(said ? new Elicitation(stimulus, VoiceMap.Neutral, VoiceMap.Phrase(stimulus - Stimulus.SaidHello)) : new Elicitation(protocol, stimulus));
        return this;
    }

    /// <summary>
    /// Adds a field of voices that brings it on, by the middle of it on the plane they all lie on (VoiceMap), and names it
    /// after a phrase and a tone that fall in it.
    /// </summary>
    public Response Said(Stimulus phrase, int tone, float x, float y)
    {
        Elicitations.Add(new Elicitation(phrase, tone, new Vector2(x, y)));
        return this;
    }

    /// <summary>A figure of this subject's own, instead of the usual one for the emotion.</summary>
    public Response Worth(EmotionMetric metric, float observed, float confirmed)
    {
        Observed[(int)metric] = observed;
        Confirmed[(int)metric] = confirmed;
        return this;
    }
}

/// <summary>A metric as the file's table and the reports show it.</summary>
public sealed class MetricInfo
{
    public EmotionMetric Id;
    public string Name;
    /// <summary>Whether more of it is good for the operator (+1) or bad (-1).</summary>
    public int Good;
    /// <summary>By Emotion: the usual multiplier before and after the emotion is confirmed.</summary>
    public (float observed, float confirmed)[] Usual;
}
