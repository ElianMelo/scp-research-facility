using System.Collections.Generic;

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

    public Elicitation(Protocol protocol, Stimulus stimulus) { Protocol = protocol; Stimulus = stimulus; }

    /// <summary>As the file writes it down: "COLD ON TARGET". Always in English: it is saved under that.</summary>
    public string Caption => EmotionCatalog.Name(Stimulus);
    /// <summary>The same in the player's language, for a terminal or a file.</summary>
    public string Written => Loc.T(Caption);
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
        Elicitations.Add(new Elicitation(protocol, stimulus));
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
