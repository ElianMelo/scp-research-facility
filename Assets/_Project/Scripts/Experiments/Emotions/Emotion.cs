using System.Collections.Generic;
using System.Text;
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

/// <summary>How an element of a combination has to stand.</summary>
public enum ElementKind
{
    /// <summary>At its level or above.</summary>
    Is,
    /// <summary>Below its level.</summary>
    Without,
    /// <summary>Below its level too, but only to keep two combinations apart: it is not part of what is written down.</summary>
    Unless,
    /// <summary>It has gone up by that much in the last few seconds.</summary>
    Sudden,
    /// <summary>It has gone down by that much in the last few seconds.</summary>
    Eased,
}

/// <summary>One thing the chamber has to be doing for a combination to hold.</summary>
public readonly struct Element
{
    public readonly Stimulus Stimulus;
    public readonly ElementKind Kind;
    public readonly float Level;

    Element(Stimulus stimulus, ElementKind kind, float level) { Stimulus = stimulus; Kind = kind; Level = level; }

    public static Element Is(Stimulus s, float level = 0.5f) => new Element(s, ElementKind.Is, level);
    public static Element Without(Stimulus s, float level = 0.2f) => new Element(s, ElementKind.Without, level);
    public static Element Unless(Stimulus s, float level = 0.5f) => new Element(s, ElementKind.Unless, level);
    public static Element Sudden(Stimulus s, float by = 0.2f) => new Element(s, ElementKind.Sudden, by);
    public static Element Eased(Stimulus s, float by = 0.2f) => new Element(s, ElementKind.Eased, by);

    /// <summary>What it adds to how particular a combination is: the most particular one that holds is the one felt.</summary>
    public int Weight => Kind switch { ElementKind.Unless => 0, ElementKind.Sudden => 2, ElementKind.Eased => 2, _ => 1 };
}

/// <summary>A combination of elements that brings an emotion on in one protocol's chamber.</summary>
public sealed class Elicitation
{
    public readonly Protocol Protocol;
    public readonly Element[] Elements;
    public readonly int Weight;

    public Elicitation(Protocol protocol, Element[] elements)
    {
        Protocol = protocol;
        Elements = elements;
        foreach (var e in elements) Weight += e.Weight;
    }

    string caption;

    /// <summary>The same in the player's language, for a terminal or a file.</summary>
    public string Written
    {
        get
        {
            var sb = new StringBuilder();
            foreach (var e in Elements)
                if (e.Kind != ElementKind.Unless) sb.Append(sb.Length > 0 ? " + " : "").Append(Loc.T(EmotionCatalog.Name(e)));
            return sb.ToString();
        }
    }

    /// <summary>As the file writes it down: "DEEP COLD, NO LIGHT". Always in English: it is saved under that.</summary>
    public string Caption
    {
        get
        {
            if (caption != null) return caption;
            var sb = new StringBuilder();
            foreach (var e in Elements)
            {
                if (e.Kind == ElementKind.Unless) continue;
                if (sb.Length > 0) sb.Append(" + ");
                sb.Append(EmotionCatalog.Name(e));
            }
            return caption = sb.ToString();
        }
    }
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

    /// <summary>Adds a combination that brings it on in a chamber.</summary>
    public Response By(Protocol protocol, params Element[] elements)
    {
        Elicitations.Add(new Elicitation(protocol, elements));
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
