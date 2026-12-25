using System;
using System.Collections.Generic;

/// <summary>
/// Works out what a subject feels from what the chamber is doing to it. Everything the operator can choose at a desk
/// (a thermal profile held on its target, a phrase the subject still has in its ear, an emission on its peak, an agent
/// at its density) is a stimulus of its own, and brings on one emotion in each subject: after it has held for a few
/// seconds, and then for exactly as long as it holds. A voice is one of many in what it does (VoiceMap): the room says which
/// it is (Voice). Nothing of the scene is in here, so that it can be tried against made-up chambers.
/// </summary>
public sealed class EmotionSense
{
    /// <summary>Seconds a condition has to hold before the emotion takes hold.</summary>
    public const float Rise = 3f;
    /// <summary>Seconds an emotion outlasts its condition, so that a reading wobbling on the edge doesn't end it: none if another takes its place.</summary>
    public const float Linger = 1.2f;
    /// <summary>Seconds after an emotion has worn off before the same one can be brought on again.</summary>
    public const float Lull = 4f;
    /// <summary>Seconds that one brought on by the override panel lasts.</summary>
    public const float Forced = 16f;
    /// <summary>The level from which a condition holds; once it does, it only has to stay near that.</summary>
    public const float Enough = 0.5f;
    const float Slack = 0.85f;

    readonly IReadOnlyList<Response> responses;
    readonly Protocol protocol;
    readonly float[] charge = new float[EmotionCatalog.Count];
    readonly float[] lull = new float[EmotionCatalog.Count];
    Elicitation leading;
    float gone, shifted;

    /// <summary>What the subject still has in its ear, by the field it falls in, or null.</summary>
    public Elicitation Voice { get; set; }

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
    /// <summary>What it feels goes on, but something else brings it on now.</summary>
    public event Action<Response, Elicitation> Shifted;
    /// <summary>It has worn off, with nothing in its place.</summary>
    public event Action<Response> Faded;

    public EmotionSense(IReadOnlyList<Response> responses, Protocol protocol)
    {
        this.responses = responses;
        this.protocol = protocol;
    }

    /// <summary>A new session: nothing has been done to it yet.</summary>
    public void Clear()
    {
        Array.Clear(charge, 0, charge.Length);
        Array.Clear(lull, 0, lull.Length);
        Felt = null; FeltBy = null; Rising = null; leading = null; Voice = null;
        FeltFor = gone = shifted = 0f;
    }

    /// <summary>Brings an emotion on at once (the override panel).</summary>
    public void Force(Response response) => Take(response, null);

    public void Step(float dt, float[] levels)
    {
        for (int i = 0; i < lull.Length; i++) lull[i] = Math.Max(0f, lull[i] - dt);

        Response best = null;
        Elicitation by = null;
        float most = 0f;
        foreach (var r in responses)
            foreach (var e in r.Elicitations)
            {
                if (e.Protocol != protocol) continue;
                float level = !e.At.HasValue ? levels[(int)e.Stimulus] : e == Voice ? 1f : 0f;
                if (level < (e == leading || e == FeltBy ? Enough * Slack : Enough) || level <= most) continue;
                best = r; by = e; most = level;
            }
        leading = by;

        if (Felt != null)
        {
            FeltFor += dt;
            gone = best == Felt ? 0f : gone + dt;
            if (FeltBy == null ? FeltFor >= Forced : best != Felt && (best != null || gone >= Linger))
            {
                var worn = Felt;
                lull[(int)worn.Emotion] = Lull;
                Felt = null; FeltBy = null; FeltFor = 0f;
                Faded?.Invoke(worn);
            }
            else if (FeltBy != null && best == Felt && by != FeltBy)
            {
                // It takes as long to be seen as it would by itself.
                shifted += dt;
                if (shifted >= Rise) { shifted = 0f; FeltBy = by; Shifted?.Invoke(Felt, by); }
            }
            else shifted = 0f;
        }

        Rising = null;
        for (int i = 0; i < charge.Length; i++)
        {
            bool builds = best != null && (int)best.Emotion == i && best != Felt && lull[i] <= 0f;
            charge[i] = Math.Max(0f, Math.Min(1f, charge[i] + (builds ? dt / Rise : -dt / 1.5f)));
            if (builds) Rising = best;
        }
        if (Rising != null && RisingBy >= 1f) Take(Rising, by);
    }

    void Take(Response response, Elicitation by)
    {
        if (Felt != null && Felt != response) lull[(int)Felt.Emotion] = Lull;
        Felt = response; FeltBy = by; FeltFor = gone = shifted = 0f;
        charge[(int)response.Emotion] = 0f;
        Rising = null;
        Reached?.Invoke(response, by);
    }
}
