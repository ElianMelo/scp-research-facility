using System;
using System.Collections.Generic;

/// <summary>
/// Works out what a subject feels from what the chamber is doing to it. It keeps the last few seconds
/// of every stimulus and an echo of each one-off, and looks for the most particular combination in the
/// subject's profile that holds. Held for a few seconds, that combination brings its emotion on. An
/// emotion lasts at least a while, as long as its combination holds up to a limit, and gives way to
/// another one. No Unity in here, so that it can be tried against made-up chambers.
/// </summary>
public sealed class EmotionSense
{
    /// <summary>Seconds a combination has to hold before the emotion takes hold.</summary>
    public const float Rise = 3f;
    /// <summary>Seconds an emotion lasts at least, and at most without being brought on anew.</summary>
    public const float Least = 6f, Most = 16f;
    /// <summary>Seconds before a stronger combination can take the place of an emotion that has just come.</summary>
    public const float Settle = 3f;
    /// <summary>Seconds after an emotion has worn off before the same one can be brought on again.</summary>
    public const float Lull = 4f;
    /// <summary>How long a one-off is still in the subject's mind, and how far back a sudden change is looked for.</summary>
    public const float Echo = 11f, Window = 5f;

    const int Samples = 20;
    /// <summary>A level only has to stay this near to what set it off.</summary>
    const float Slack = 0.85f;

    readonly IReadOnlyList<Response> responses;
    readonly Protocol protocol;
    readonly int stimuli;
    readonly float[,] past;
    readonly float[] echo, echoLeft;
    readonly float[] charge = new float[6];
    readonly float[] lull = new float[6];
    int filled, next;
    float sampleIn;
    Elicitation leading;

    /// <summary>What it feels now, or null.</summary>
    public Response Felt { get; private set; }
    /// <summary>What brought it on.</summary>
    public Elicitation FeltBy { get; private set; }
    public float FeltFor { get; private set; }
    /// <summary>What is building up in it, or null, and how far (0 to 1).</summary>
    public Response Rising { get; private set; }
    public float RisingBy => Rising == null ? 0f : charge[(int)Rising.Emotion];

    /// <summary>An emotion has just taken hold.</summary>
    public event Action<Response, Elicitation> Reached;
    /// <summary>It has worn off, with nothing in its place.</summary>
    public event Action<Response> Faded;

    public EmotionSense(IReadOnlyList<Response> responses, Protocol protocol, int stimuli)
    {
        this.responses = responses;
        this.protocol = protocol;
        this.stimuli = stimuli;
        past = new float[Samples, stimuli];
        echo = new float[stimuli];
        echoLeft = new float[stimuli];
    }

    /// <summary>A new session: nothing has been done to it yet.</summary>
    public void Clear()
    {
        filled = next = 0;
        sampleIn = 0f;
        Array.Clear(echo, 0, stimuli);
        Array.Clear(echoLeft, 0, stimuli);
        Array.Clear(charge, 0, charge.Length);
        Array.Clear(lull, 0, lull.Length);
        Felt = null; FeltBy = null; Rising = null; leading = null;
        FeltFor = 0f;
    }

    /// <summary>
    /// Something was just done to it. A voice begins a new sentence: what the last one said is
    /// forgotten, so that each transmission is a combination of its own.
    /// </summary>
    public void Hit(Stimulus stimulus, float amount)
    {
        if (stimulus == Stimulus.Voice)
            for (int i = 0; i < Said.Length; i++) echoLeft[(int)Said[i]] = 0f;
        if (amount <= 0f) return;
        echo[(int)stimulus] = amount;
        echoLeft[(int)stimulus] = Echo;
    }

    static readonly Stimulus[] Said =
    {
        Stimulus.Question, Stimulus.Plea, Stimulus.Hostile, Stimulus.Fear, Stimulus.Shrill, Stimulus.Contact, Stimulus.Joy, Stimulus.Sorrow,
    };

    /// <summary>Brings an emotion on at once (the override panel).</summary>
    public void Force(Response response) => Take(response, null);

    public void Step(float dt, float[] levels)
    {
        for (int i = 0; i < stimuli; i++) if (echoLeft[i] > 0f) echoLeft[i] -= dt;
        for (int i = 0; i < lull.Length; i++) lull[i] = Math.Max(0f, lull[i] - dt);

        Response best = null;
        Elicitation by = null;
        bool feltHolds = false;
        foreach (var r in responses)
            foreach (var e in r.Elicitations)
            {
                if (e.Protocol != protocol || !Holds(e, levels)) continue;
                if (r == Felt) feltHolds = true;
                // Between two just as particular, the one already building stays.
                if (by == null || e.Weight > by.Weight || e.Weight == by.Weight && e == leading) { best = r; by = e; }
            }
        leading = by;

        sampleIn -= dt;
        if (sampleIn <= 0f)
        {
            sampleIn += Window / Samples;
            for (int i = 0; i < stimuli; i++) past[next, i] = levels[i];
            next = (next + 1) % Samples;
            if (filled < Samples) filled++;
        }

        if (Felt != null)
        {
            FeltFor += dt;
            if (FeltFor >= Most || FeltFor >= Least && !feltHolds)
            {
                var worn = Felt;
                lull[(int)worn.Emotion] = Lull;
                Felt = null; FeltBy = null; FeltFor = 0f;
                Faded?.Invoke(worn);
            }
        }

        Rising = null;
        for (int i = 0; i < charge.Length; i++)
        {
            bool builds = best != null && (int)best.Emotion == i && best != Felt && lull[i] <= 0f;
            charge[i] = Math.Max(0f, Math.Min(1f, charge[i] + (builds ? dt / Rise : -dt / 1.5f)));
            if (builds) Rising = best;
        }
        if (Rising != null && RisingBy >= 1f && (Felt == null || FeltFor >= Settle)) Take(Rising, by);
    }

    void Take(Response response, Elicitation by)
    {
        if (Felt != null && Felt != response) lull[(int)Felt.Emotion] = Lull;
        Felt = response; FeltBy = by; FeltFor = 0f;
        charge[(int)response.Emotion] = 0f;
        Rising = null;
        Reached?.Invoke(response, by);
    }

    bool Holds(Elicitation e, float[] levels)
    {
        float slack = e == leading || e == FeltBy ? Slack : 1f;
        foreach (var x in e.Elements)
        {
            int s = (int)x.Stimulus;
            float now = echoLeft[s] > 0f ? Math.Max(levels[s], echo[s]) : levels[s];
            switch (x.Kind)
            {
                case ElementKind.Is: if (now < x.Level * slack) return false; break;
                case ElementKind.Without: if (now >= x.Level / slack) return false; break;
                case ElementKind.Unless: if (now >= x.Level) return false; break;
                case ElementKind.Sudden: if (now - Past(s, false) < x.Level * slack) return false; break;
                case ElementKind.Eased: if (Past(s, true) - now < x.Level * slack) return false; break;
            }
        }
        return true;
    }

    /// <summary>The most, or the least, of a stimulus in the last few seconds.</summary>
    float Past(int stimulus, bool most)
    {
        if (filled == 0) return most ? float.MinValue : float.MaxValue;
        float value = past[0, stimulus];
        for (int i = 1; i < filled; i++) value = most ? Math.Max(value, past[i, stimulus]) : Math.Min(value, past[i, stimulus]);
        return value;
    }
}
