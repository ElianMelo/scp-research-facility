using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

/// <summary>Where a node stands for the player.</summary>
public enum NodeState
{
    /// <summary>Not drawn at all: nothing next to it is known yet.</summary>
    Hidden,
    /// <summary>Drawn as a redacted silhouette: a prerequisite shows, but not all are authorized.</summary>
    Classified,
    /// <summary>Its prerequisites are authorized and it has levels left to buy.</summary>
    Available,
    /// <summary>Every level bought.</summary>
    Maxed,
}

/// <summary>What happened when the player tried to buy a node.</summary>
public enum PurchaseResult { Bought, Maxed, Classified, TooExpensive, Unknown }

/// <summary>
/// The facility's research record, kept between runs and between sessions of the game: knowledge,
/// the levels bought in the research grid, the runs on file and the sessions archived for each
/// pairing of subject and protocol (the cross-test record), each subject's file (ScpArchive) and what has
/// been found out about each protocol (ProtocolSheet).
/// Saved as JSON in the player's data folder after every change that matters.
/// </summary>
public static class ResearchProgress
{
    [Serializable]
    class SaveData
    {
        public float knowledge;
        public float lifetime;
        public int runs;
        public List<string> ids = new List<string>();
        public List<int> levels = new List<int>();
        public List<string> pairings = new List<string>();
        public List<int> pairingSessions = new List<int>();
        public List<ScpArchive.Record> files = new List<ScpArchive.Record>();
        public List<string> findings = new List<string>();
        public List<string> unreadFindings = new List<string>();
        public bool trained, trainingSeen;
    }

    static readonly Dictionary<string, int> levels = new Dictionary<string, int>();
    static readonly Dictionary<string, int> pairings = new Dictionary<string, int>();
    static readonly HashSet<string> findings = new HashSet<string>(), unreadFindings = new HashSet<string>();
    static float knowledge;
    static float lifetime;
    static int runs;
    static bool trained, trainingSeen;
    static bool loaded;
    // The facility's own record, put away while a training run works on an empty one (Rehearse).
    static string shelved;

    /// <summary>Knowledge or a node changed (buy, credit, cheat, wipe).</summary>
    public static event Action Changed;

    static string SavePath => Path.Combine(Application.persistentDataPath, "research_progress.json");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        loaded = false;
        shelved = null;
        Changed = null;
    }

    public static float Knowledge { get { Load(); return knowledge; } }
    public static float Lifetime { get { Load(); return lifetime; } }
    public static int Runs { get { Load(); return runs; } }

    public static int Level(string id)
    {
        Load();
        if (id == UpgradeCatalog.Root) return 1;
        return levels.TryGetValue(id, out var l) ? l : 0;
    }

    /// <summary>Whether a node is authorized (at least one level). A null or empty id counts as owned.</summary>
    public static bool Has(string id) => string.IsNullOrEmpty(id) || Level(id) > 0;

    public static NodeState State(UpgradeNode node)
    {
        int level = Level(node.Id);
        if (level >= node.MaxLevel) return NodeState.Maxed;
        if (node.Requires.All(Has)) return NodeState.Available;
        return node.Requires.Any(r => Visible(UpgradeCatalog.Get(r))) ? NodeState.Classified : NodeState.Hidden;
    }

    /// <summary>Shown with its name: authorized, or ready to authorize.</summary>
    public static bool Visible(UpgradeNode node) => node != null && State(node) is NodeState.Available or NodeState.Maxed;

    public static int NextCost(UpgradeNode node) => node.Cost(Level(node.Id));

    public static bool CanAfford(UpgradeNode node) => State(node) == NodeState.Available && Knowledge >= NextCost(node);

    /// <summary>Nodes the player could buy right now.</summary>
    public static int AffordableCount() => UpgradeCatalog.Nodes.Count(CanAfford);

    public static int OwnedCount() => UpgradeCatalog.Nodes.Count(n => Level(n.Id) > 0);

    public static PurchaseResult TryBuy(UpgradeNode node)
    {
        if (node == null) return PurchaseResult.Unknown;
        switch (State(node))
        {
            case NodeState.Maxed: return PurchaseResult.Maxed;
            case NodeState.Hidden:
            case NodeState.Classified: return PurchaseResult.Classified;
        }
        int cost = NextCost(node);
        if (knowledge < cost) return PurchaseResult.TooExpensive;
        knowledge -= cost;
        levels[node.Id] = Level(node.Id) + 1;
        Save();
        Changed?.Invoke();
        return PurchaseResult.Bought;
    }

    /// <summary>The sum a stat gets from every node bought.</summary>
    public static float Stat(UpgradeStat stat)
    {
        if (stat == UpgradeStat.None) return 0f;
        Load();
        float total = 0f;
        foreach (var node in UpgradeCatalog.Nodes)
            if (node.Stat == stat) total += node.PerLevel * Level(node.Id);
        return total;
    }

    /// <summary>Credits knowledge to the facility (runs filed, their stipends, cheats).</summary>
    public static void AddKnowledge(float amount, bool countsAsEarned = true)
    {
        Load();
        knowledge = Mathf.Max(0f, knowledge + amount);
        if (countsAsEarned && amount > 0f) lifetime += amount;
        Save();
        Changed?.Invoke();
    }

    public static bool TrySpend(float amount)
    {
        Load();
        if (amount > knowledge) return false;
        knowledge -= amount;
        Save();
        Changed?.Invoke();
        return true;
    }

    static string PairingKey(SubjectId subject, Protocol protocol) => $"{subject}/{protocol}";

    /// <summary>Sessions on file for a pairing of subject and protocol: those of every run that was filed.</summary>
    public static int Sessions(SubjectId subject, Protocol protocol)
    {
        Load();
        return pairings.TryGetValue(PairingKey(subject, protocol), out var n) ? n : 0;
    }

    /// <summary>How many pairings have a session on file.</summary>
    public static int PairingsOnFile()
    {
        Load();
        return pairings.Count(p => p.Value > 0);
    }

    public static void RecordSession(SubjectId subject, Protocol protocol, int count = 1)
    {
        Load();
        pairings[PairingKey(subject, protocol)] = Sessions(subject, protocol) + count;
        Save();
        Changed?.Invoke();
    }

    /// <summary>What has been found out about running a protocol (ProtocolSheet.Key).</summary>
    public static bool HasFinding(string key) { Load(); return findings.Contains(key); }
    /// <summary>Found out, and not yet seen on the protocol's sheet.</summary>
    public static bool UnreadFinding(string key) { Load(); return unreadFindings.Contains(key); }

    /// <summary>Files a finding; false if it was on file already.</summary>
    public static bool AddFinding(string key)
    {
        Load();
        if (!findings.Add(key)) return false;
        unreadFindings.Add(key);
        Save();
        return true;
    }

    public static void ReadFinding(string key)
    {
        Load();
        if (unreadFindings.Remove(key)) Save();
    }

    // ---------------------------------------------------------------- the training run

    /// <summary>The training has been gone through to its end, and paid for: that is done once.</summary>
    public static bool Trained { get { Load(); return trained; } }
    /// <summary>It has been offered, and gone through or left: it doesn't come by itself again.</summary>
    public static bool TrainingSeen { get { Load(); return trainingSeen; } }

    /// <summary>
    /// Puts the facility's record away and goes on with an empty one, of which nothing is saved: a training run
    /// (TrainingRun) has the desk, the file and the findings of a first day, whoever does it, and leaves no trace.
    /// </summary>
    public static void Rehearse()
    {
        if (shelved != null) return;
        Load();
        shelved = JsonUtility.ToJson(Written());
        Read(new SaveData());
    }

    /// <summary>Takes the facility's record out again, as it was. Nobody is told: the room it was for is on its way out.</summary>
    public static void EndRehearsal()
    {
        if (shelved == null) return;
        var data = JsonUtility.FromJson<SaveData>(shelved);
        shelved = null;
        Read(data);
    }

    /// <summary>Files that the training was seen, and whether to its end. Returns the knowledge that it pays, which it does once.</summary>
    public static int FileTraining(bool done, int pay)
    {
        Load();
        bool first = done && !trained;
        trainingSeen = true;
        trained |= done;
        if (first) { knowledge += pay; lifetime += pay; }
        Save();
        return first ? pay : 0;
    }

    public static void RecordRun()
    {
        Load();
        runs++;
        Save();
        Changed?.Invoke();
    }

    /// <summary>Debug: every node to its last level.</summary>
    public static void AuthorizeAll()
    {
        Load();
        foreach (var node in UpgradeCatalog.Nodes) levels[node.Id] = node.MaxLevel;
        Save();
        Changed?.Invoke();
    }

    /// <summary>Debug: back to a new facility.</summary>
    public static void Wipe()
    {
        Load();
        levels.Clear();
        pairings.Clear();
        findings.Clear();
        unreadFindings.Clear();
        ScpArchive.Wipe();
        knowledge = lifetime = 0f;
        runs = 0;
        trained = trainingSeen = false;
        // Asked for in the middle of a training run, it is the facility's record that goes.
        if (shelved != null) { shelved = JsonUtility.ToJson(new SaveData()); Write(new SaveData()); }
        Save();
        Changed?.Invoke();
    }

    /// <summary>For ScpArchive, whose records are kept in the same save.</summary>
    public static void EnsureLoaded() => Load();
    public static void SaveNow() { Load(); Save(); }

    static void Load()
    {
        if (loaded) return;
        loaded = true;
        Empty();
        try
        {
            if (!File.Exists(SavePath)) return;
            var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath));
            if (data != null) Read(data);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"Research progress could not be read ({e.Message}); starting a new facility.");
        }
    }

    static void Empty()
    {
        levels.Clear();
        pairings.Clear();
        findings.Clear();
        unreadFindings.Clear();
        knowledge = lifetime = 0f;
        runs = 0;
        trained = trainingSeen = false;
    }

    /// <summary>Takes over what a record says.</summary>
    static void Read(SaveData data)
    {
        Empty();
        knowledge = data.knowledge;
        lifetime = data.lifetime;
        runs = data.runs;
        trained = data.trained;
        trainingSeen = data.trainingSeen;
        for (int i = 0; i < data.ids.Count && i < data.levels.Count; i++)
            if (UpgradeCatalog.Get(data.ids[i]) != null) levels[data.ids[i]] = data.levels[i];
        if (data.pairings != null && data.pairingSessions != null)
            for (int i = 0; i < data.pairings.Count && i < data.pairingSessions.Count; i++) pairings[data.pairings[i]] = data.pairingSessions[i];
        if (data.findings != null) findings.UnionWith(data.findings);
        if (data.unreadFindings != null) unreadFindings.UnionWith(data.unreadFindings);
        ScpArchive.Restore(data.files);
    }

    static SaveData Written()
    {
        var data = new SaveData { knowledge = knowledge, lifetime = lifetime, runs = runs, trained = trained, trainingSeen = trainingSeen, files = ScpArchive.Stored(), findings = findings.ToList(), unreadFindings = unreadFindings.ToList() };
        foreach (var pair in levels)
        {
            data.ids.Add(pair.Key);
            data.levels.Add(pair.Value);
        }
        foreach (var pair in pairings)
        {
            data.pairings.Add(pair.Key);
            data.pairingSessions.Add(pair.Value);
        }
        return data;
    }

    static void Save()
    {
        // A training run leaves no trace.
        if (shelved == null) Write(Written());
    }

    static void Write(SaveData data)
    {
        try { File.WriteAllText(SavePath, JsonUtility.ToJson(data, true)); }
        catch (Exception e) { Debug.LogWarning("Research progress could not be saved: " + e.Message); }
    }
}
