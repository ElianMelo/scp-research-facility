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

    /// <summary>What an emotion is worth the first time that something brings it on, all at once.</summary>
    public readonly struct Pack
    {
        /// <summary>What the archive has it under (ScpArchive.Key).</summary>
        public readonly string Key;
        public readonly Emotion Emotion;
        public readonly float Amount;
        /// <summary>Which of the pairing's it is, from 1, and how many there are.</summary>
        public readonly int Number, Of;
        public Pack(string key, Emotion emotion, float amount, int number, int of) { Key = key; Emotion = emotion; Amount = amount; Number = number; Of = of; }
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

    /// <summary>The packs in what is gathered: a breach takes them too, and then they can be had again.</summary>
    public readonly List<Pack> Packs = new List<Pack>();
    public Pack LastPack { get; private set; }
    public float PackAt { get; private set; } = -99f;
    /// <summary>How many of them the run has filed.</summary>
    public int PacksFiled { get; private set; }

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

    /// <summary>An emotion found for the first time.</summary>
    public void Find(Pack pack)
    {
        Packs.Add(pack);
        Gathered += pack.Amount;
        LastPack = pack;
        PackAt = Time.time;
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
        Packs.Clear();
        PackAt = -99f;
        if (gone > 0) { LostAt = Time.time; LastLost = gone; }
        return gone;
    }

    /// <summary>The run is over: what it gathered is the facility's. Returns how much that is.</summary>
    public int File()
    {
        Pause();
        int earned = Mathf.FloorToInt(Gathered);
        Gathered = 0f;
        PacksFiled += Packs.Count;
        Packs.Clear();
        Filed += earned;
        return earned;
    }
}
