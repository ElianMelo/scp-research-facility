using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What a run has gathered and not yet filed. Knowledge comes in by itself for every second an
/// experiment runs, more of it for what the room and the subject add (the factors); it is filed when the
/// run ends, and all of it is lost if containment breaks before that.
/// </summary>
public class RunLedger
{
    /// <summary>A thing that makes the rate what it is: its name in English, and what it multiplies by. An emotion that isn't on file yet doesn't say how much.</summary>
    public readonly struct Factor
    {
        public readonly string Name;
        public readonly float By;
        public readonly bool Unknown;
        public Factor(string name, float by, bool unknown = false) { Name = name; By = by; Unknown = unknown; }
    }

    /// <summary>Gathered in this run, and lost with it if containment breaks.</summary>
    public float Gathered { get; private set; }
    /// <summary>Knowledge a second now; nothing while no experiment runs, or it isn't recorded.</summary>
    public float Rate { get; private set; }
    /// <summary>The best rate of the run, what breaches took, and what was filed at the end of it.</summary>
    public float Best { get; private set; }
    public float Lost { get; private set; }
    public int Filed { get; private set; }
    /// <summary>Time of the last loss and of the last one-off, for what shows them.</summary>
    public float LostAt { get; private set; } = -99f;
    public float FoundAt { get; private set; } = -99f;
    public float LastFound { get; private set; }
    public float LastLost { get; private set; }

    public readonly List<Factor> Factors = new List<Factor>();

    /// <summary>One frame of a running experiment.</summary>
    public void Earn(float rate, float dt)
    {
        Rate = Mathf.Max(0f, rate);
        Gathered += Rate * dt;
        if (Rate > Best) Best = Rate;
    }

    /// <summary>Something found, all at once.</summary>
    public void Find(float amount)
    {
        if (amount <= 0f) return;
        Gathered += amount;
        LastFound = amount;
        FoundAt = Time.time;
    }

    public void Pause()
    {
        Rate = 0f;
        Factors.Clear();
    }

    /// <summary>Containment broke: everything the run had gathered goes with it. Returns how much that was.</summary>
    public int Forfeit()
    {
        Pause();
        int gone = Mathf.FloorToInt(Gathered);
        Lost += Gathered;
        Gathered = 0f;
        if (gone > 0) { LostAt = Time.time; LastLost = gone; }
        return gone;
    }

    /// <summary>The run is over: what it gathered is the facility's. Returns how much that is.</summary>
    public int File()
    {
        Pause();
        int earned = Mathf.FloorToInt(Gathered);
        Gathered = 0f;
        Filed += earned;
        return earned;
    }
}
