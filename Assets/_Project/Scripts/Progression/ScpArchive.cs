using System;
using System.Collections.Generic;
using System.Linq;
using Random = UnityEngine.Random;

/// <summary>
/// How far each subject has been researched: the fragments of its file declassified so far, and how
/// often each of its emotions was reached. Running an experiment on a subject turns up its file a
/// fragment at a time, a test log only by running that protocol. An emotion's figures are unknown
/// until it has been reached often enough (5 to 15 times, drawn for each); then they are written into
/// the file, and are better from then on. Saved with ResearchProgress.
/// </summary>
public static class ScpArchive
{
    /// <summary>One subject's file as it is saved.</summary>
    [Serializable]
    public class Record
    {
        public string subject;
        /// <summary>Seconds of experiment put towards the next fragment.</summary>
        public float study;
        public List<string> fragments = new List<string>();
        /// <summary>Those of them not looked at in the file yet.</summary>
        public List<string> unread = new List<string>();
        /// <summary>By Emotion: times reached, and times needed to confirm it.</summary>
        public int[] reached = new int[EmotionCatalog.Count];
        public int[] needed = new int[EmotionCatalog.Count];
        /// <summary>The combinations that have brought an emotion on.</summary>
        public List<string> combinations = new List<string>();
        /// <summary>Those of them not looked at in the file yet, and those whose pack of knowledge has been filed.</summary>
        public List<string> unseen = new List<string>();
        public List<string> packs = new List<string>();
        /// <summary>What was said when a voice first did: the combination, a tab, and VoiceMap.Note.</summary>
        public List<string> said = new List<string>();
    }

    /// <summary>What came of an emotion reached.</summary>
    public struct Observation
    {
        public int Times, Needed;
        /// <summary>It is confirmed with this one, or this combination was not on file yet.</summary>
        public bool ConfirmedNow, NewCombination;
    }

    /// <summary>What a confirmed emotion counts for in the file's percentage, in fragments.</summary>
    const int EmotionWeight = 2;
    /// <summary>Seconds of experiment for the first fragment, and how much more each one takes than the last.</summary>
    const float FirstFragment = 4f, FragmentStep = 0.38f;
    /// <summary>How much sooner fragments come while the subject feels something, and what an emotion seen for the first time is worth in seconds.</summary>
    public const float StirredStudy = 1.5f;
    const float NewCombinationStudy = 5f;

    static readonly Dictionary<SubjectId, Record> records = new Dictionary<SubjectId, Record>();

    /// <summary>A file has changed (a fragment, an observation, or all of them wiped or loaded).</summary>
    public static event Action Changed;

    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        records.Clear();
        Changed = null;
    }

    // ---------------------------------------------------------------- saving (ResearchProgress)

    public static void Restore(List<Record> saved)
    {
        records.Clear();
        if (saved != null)
            foreach (var r in saved)
                if (r != null && Enum.TryParse(r.subject, out SubjectId id)) records[id] = Mend(r, id);
        Changed?.Invoke();
    }

    public static List<Record> Stored() => records.Values.ToList();

    /// <summary>A file saved by another version: arrays of the right length, nothing that is no longer in the text.</summary>
    static Record Mend(Record r, SubjectId id)
    {
        var keys = new HashSet<string>(ScpFile.Of(id).Fragments.Select(f => f.Key));
        // A file without any text is one whose table didn't load: what was found is kept.
        r.fragments = (r.fragments ?? new List<string>()).Where(k => keys.Count == 0 || keys.Contains(k)).Distinct().ToList();
        r.unread = (r.unread ?? new List<string>()).Where(r.fragments.Contains).Distinct().ToList();
        r.combinations ??= new List<string>();
        r.unseen = (r.unseen ?? new List<string>()).Where(r.combinations.Contains).Distinct().ToList();
        r.packs = (r.packs ?? new List<string>()).Distinct().ToList();
        r.said ??= new List<string>();
        Array.Resize(ref r.reached, EmotionCatalog.Count);
        Array.Resize(ref r.needed, EmotionCatalog.Count);
        Draw(r);
        return r;
    }

    static void Draw(Record r)
    {
        for (int i = 0; i < r.needed.Length; i++)
            if (r.needed[i] < EmotionCatalog.FewestObservations || r.needed[i] > EmotionCatalog.MostObservations)
                r.needed[i] = Random.Range(EmotionCatalog.FewestObservations, EmotionCatalog.MostObservations + 1);
    }

    static Record Of(SubjectId id)
    {
        ResearchProgress.EnsureLoaded();
        if (records.TryGetValue(id, out var r)) return r;
        r = new Record { subject = id.ToString() };
        Draw(r);
        return records[id] = r;
    }

    static void Save()
    {
        ResearchProgress.SaveNow();
        Changed?.Invoke();
    }

    // ---------------------------------------------------------------- the file

    public static bool Declassified(SubjectId id, Fragment f) => Of(id).fragments.Contains(f.Key);
    public static bool Unread(SubjectId id, Fragment f) => Of(id).unread.Contains(f.Key);
    /// <summary>Fragments declassified since the file was last read.</summary>
    public static int UnreadCount(SubjectId id) => Of(id).unread.Count;
    public static int Count(SubjectId id) => Of(id).fragments.Count;

    /// <summary>How much of the subject is known, 0 to 1: its fragments, and its emotions confirmed.</summary>
    public static float Progress(SubjectId id)
    {
        var r = Of(id);
        int confirmed = 0;
        for (int i = 0; i < r.reached.Length; i++) if (r.reached[i] >= r.needed[i]) confirmed++;
        return (r.fragments.Count + confirmed * EmotionWeight) / (float)(ScpFile.Of(id).Fragments.Count + EmotionCatalog.Count * EmotionWeight);
    }

    /// <summary>The same in whole per cent: 100 only when nothing is left.</summary>
    public static int Percent(SubjectId id)
    {
        float p = Progress(id);
        return p >= 1f ? 100 : Math.Min(99, (int)(p * 100f));
    }

    /// <summary>How much of what a protocol's sessions can turn up is out: 0 to 1.</summary>
    public static float LogProgress(SubjectId id, Protocol protocol)
    {
        var section = ScpFile.Of(id).Section(ScpFile.Log(protocol));
        return section.Fragments.Count(f => Declassified(id, f)) / Math.Max(1f, section.Fragments.Count);
    }

    static float Cost(Record r) => FirstFragment + FragmentStep * r.fragments.Count;

    /// <summary>How far the next fragment is, 0 to 1; or nothing left for this protocol's sessions to find.</summary>
    public static float NextFragment(SubjectId id, Protocol protocol) => Candidates(id, protocol).Count == 0 ? 0f : Math.Min(1f, Of(id).study / Cost(Of(id)));

    /// <summary>Whether sessions of a protocol still turn anything up in this file.</summary>
    public static bool Exhausted(SubjectId id, Protocol protocol) => Candidates(id, protocol).Count == 0;

    /// <summary>What a protocol's sessions can declassify, the least deep first.</summary>
    static List<Fragment> Candidates(SubjectId id, Protocol protocol)
    {
        var known = Of(id).fragments;
        return ScpFile.Of(id).Fragments
            .Where(f => (f.Section.Protocol == null || f.Section.Protocol == protocol) && !known.Contains(f.Key))
            .OrderBy(f => f.Depth).ToList();
    }

    /// <summary>
    /// Time spent running an experiment on a subject. Returns the fragment it has just turned up, one
    /// of the least deep still blacked out, or null.
    /// </summary>
    public static Fragment Study(SubjectId id, Protocol protocol, float seconds)
    {
        var r = Of(id);
        r.study += seconds;
        return r.study < Cost(r) ? null : Declassify(id, protocol, true);
    }

    /// <summary>Declassifies the next fragment.</summary>
    public static Fragment Declassify(SubjectId id, Protocol protocol, bool paid = false)
    {
        var r = Of(id);
        var open = Candidates(id, protocol);
        if (open.Count == 0) { r.study = 0f; return null; }
        if (paid) r.study -= Cost(r);
        var f = open[Random.Range(0, Math.Min(4, open.Count))];
        r.fragments.Add(f.Key);
        r.unread.Add(f.Key);
        Save();
        return f;
    }

    /// <summary>The fragments have been seen in the file.</summary>
    public static void MarkRead(SubjectId id, IEnumerable<Fragment> read)
    {
        var r = Of(id);
        int before = r.unread.Count;
        foreach (var f in read) r.unread.Remove(f.Key);
        if (r.unread.Count != before) Save();
    }

    // ---------------------------------------------------------------- emotions

    public static int Reached(SubjectId id, Emotion e) => Of(id).reached[(int)e];
    public static int Needed(SubjectId id, Emotion e) => Of(id).needed[(int)e];
    /// <summary>Reached often enough: its figures are on file, and better for it.</summary>
    public static bool Confirmed(SubjectId id, Emotion e) => Reached(id, e) >= Needed(id, e);
    public static int ConfirmedCount(SubjectId id)
    {
        int n = 0;
        for (int i = 0; i < EmotionCatalog.Count; i++) if (Confirmed(id, (Emotion)i)) n++;
        return n;
    }

    /// <summary>What a combination is saved under.</summary>
    public static string Key(Emotion e, Elicitation by) => $"{e}/{by.Protocol}/{by.Caption}";

    /// <summary>Whether a combination has been seen to bring an emotion on.</summary>
    public static bool Known(SubjectId id, Emotion e, Elicitation by) => Of(id).combinations.Contains(Key(e, by));

    /// <summary>What brought an emotion on, in the player's language: for a voice, the one that first did it here.</summary>
    public static string Written(SubjectId id, Emotion e, Elicitation by)
    {
        if (by.At.HasValue)
        {
            string of = Key(e, by) + '\t', line = Of(id).said.Find(s => s.StartsWith(of, StringComparison.Ordinal));
            if (line != null && VoiceMap.Written(line.Substring(of.Length)) is string said) return said;
        }
        return by.Written;
    }

    /// <summary>A combination has brought on what the subject feels, for the first time: true if it wasn't on file. said is the voice that did it (VoiceMap.Note).</summary>
    public static bool Note(SubjectId id, Emotion e, Elicitation by, string said)
    {
        if (by == null || Known(id, e, by)) return false;
        var r = Of(id);
        r.combinations.Add(Key(e, by));
        r.unseen.Add(Key(e, by));
        if (said != null) r.said.Add($"{Key(e, by)}\t{said}");
        r.study += NewCombinationStudy * by.Worth;
        Save();
        return true;
    }

    /// <summary>An emotion was reached, by a combination (or by the override panel, with none).</summary>
    public static Observation Observe(SubjectId id, Emotion e, Elicitation by, string said = null)
    {
        var r = Of(id);
        bool before = Confirmed(id, e);
        r.reached[(int)e]++;
        var o = new Observation { Times = r.reached[(int)e], Needed = r.needed[(int)e], ConfirmedNow = !before && Confirmed(id, e) };
        o.NewCombination = Note(id, e, by, said);
        if (!o.NewCombination) Save();
        return o;
    }

    // ---------------------------------------------------------------- what is new in the file, and packs of knowledge

    /// <summary>A combination seen in the chamber, but not in the file yet.</summary>
    public static bool Unseen(SubjectId id, string key) => Of(id).unseen.Contains(key);
    public static int UnseenCount(SubjectId id, Protocol protocol) => Of(id).unseen.Count(k => In(k, protocol));
    public static void MarkSeen(SubjectId id, string key)
    {
        if (Of(id).unseen.Remove(key)) Save();
    }

    static bool In(string key, Protocol protocol) => key.Contains($"/{protocol}/");

    /// <summary>Whether a combination's pack is the facility's already: it is paid once, with the run that files it (ExperimentController.Discover).</summary>
    public static bool PackFiled(SubjectId id, string key) => Of(id).packs.Contains(key);
    /// <summary>How many of a pairing's packs have been filed.</summary>
    public static int PacksFiled(SubjectId id, Protocol protocol) => Of(id).packs.Count(k => In(k, protocol));

    public static void FilePacks(SubjectId id, IEnumerable<string> keys)
    {
        var r = Of(id);
        int before = r.packs.Count;
        foreach (var k in keys) if (!r.packs.Contains(k)) r.packs.Add(k);
        if (r.packs.Count != before) Save();
    }

    /// <summary>Debug: everything in every file.</summary>
    public static void OpenAll(SubjectId id)
    {
        var r = Of(id);
        foreach (var f in ScpFile.Of(id).Fragments)
            if (!r.fragments.Contains(f.Key)) { r.fragments.Add(f.Key); r.unread.Add(f.Key); }
        foreach (var response in SubjectCatalog.Of(id).Emotions)
        {
            int i = (int)response.Emotion;
            r.reached[i] = Math.Max(r.reached[i], r.needed[i]);
            foreach (var by in response.Elicitations)
                if (!Known(id, response.Emotion, by)) r.combinations.Add(Key(response.Emotion, by));
        }
        Save();
    }

    public static void Wipe()
    {
        records.Clear();
        Changed?.Invoke();
    }
}
