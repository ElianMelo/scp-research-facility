using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One protocol's sheet, in the player's language: what it is for, how it is run, and what has been found
/// out about running it. The texts are in the "SCP Files" table ("protocol/thermal.purpose", ".method",
/// ".findings"). A finding is a line of the last one, "what to try|what it shows", with what it shows in
/// [[double brackets]]: under a bar until the operator has done it (ProtocolStudy). They are known by their
/// place, so every language has as many lines as English, in the same order.
/// </summary>
public sealed class ProtocolSheet
{
    /// <summary>What there is to find out in each protocol, in the order of its lines, and the research node without which it can't be tried yet.</summary>
    static readonly (string id, string needs)[][] Ids =
    {
        new[] { ("target", ""), ("emotion", ""), ("stirs", ""), ("calm", ""), ("moves", ""), ("swing", ""), ("direction", ""), ("air", "t_humid") },
        new[] { ("match", ""), ("emotion", ""), ("stirs", ""), ("calm", ""), ("silence", ""), ("trial", ""), ("shrill", "p_dial"), ("hostile", "p_eq2") },
        new[] { ("near", ""), ("emotion", ""), ("stirs", ""), ("calm", ""), ("moves", ""), ("output", "r_stick"), ("dose", "r_ion"), ("burst", "r_burst") },
        new[] { ("target", ""), ("emotion", ""), ("stirs", ""), ("calm", ""), ("first", ""), ("toxic", ""), ("air", "c_vent"), ("purge", "c_purge") },
    };

    public static int Count(Protocol protocol) => Ids[(int)protocol].Length;
    public static string Id(Protocol protocol, int i) => Ids[(int)protocol][i].id;
    public static string Needs(Protocol protocol, int i) => Ids[(int)protocol][i].needs;
    public static int Place(Protocol protocol, string id) => System.Array.FindIndex(Ids[(int)protocol], f => f.id == id);
    /// <summary>What a finding is saved under.</summary>
    public static string Key(Protocol protocol, int i) => $"{protocol}/{Id(protocol, i)}";

    public static bool Known(Protocol protocol, int i) => ResearchProgress.HasFinding(Key(protocol, i));
    public static int KnownCount(Protocol protocol)
    {
        int n = 0;
        for (int i = 0; i < Count(protocol); i++) if (Known(protocol, i)) n++;
        return n;
    }

    public readonly Protocol Protocol;
    public readonly string Purpose, Method;
    /// <summary>What to try, and what it shows: plain words, and what is under the bar.</summary>
    public readonly List<(string hint, FileSection text)> Findings = new List<(string, FileSection)>();

    static readonly ProtocolSheet[] sheets = new ProtocolSheet[SubjectCatalog.ProtocolCount];
    static int language = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => language = -1;

    public static ProtocolSheet Of(Protocol protocol)
    {
        if (language != Loc.Current)
        {
            System.Array.Clear(sheets, 0, sheets.Length);
            language = Loc.Current;
        }
        return sheets[(int)protocol] ??= new ProtocolSheet(protocol);
    }

    static string Entry(Protocol p, string part) => $"protocol/{p.ToString().ToLowerInvariant()}.{part}";

    ProtocolSheet(Protocol protocol)
    {
        Protocol = protocol;
        Purpose = Loc.Prose(Entry(protocol, "purpose"));
        Method = Loc.Prose(Entry(protocol, "method"));
        string key = Entry(protocol, "findings");
        var lines = Loc.Prose(key).Split('\n');
        if (lines.Length != Count(protocol)) lines = Loc.Prose(key, true).Split('\n');
        foreach (var line in lines)
        {
            int cut = line.IndexOf('|');
            Findings.Add((cut < 0 ? "" : line.Substring(0, cut).Trim(), ScpFile.Parse(key, line.Substring(cut + 1).Trim(), protocol)));
        }
    }
}

/// <summary>
/// Finds out about a protocol by running it: the room says what the operator has just brought about (Found,
/// or Hold for what has to last), and the first time each of these is done its line on the protocol's sheet
/// comes out from under its bar. It is logged, and worth a good while of the passive gain at once.
/// </summary>
public sealed class ProtocolStudy
{
    /// <summary>What a finding is worth, in seconds of the passive gain.</summary>
    const float Worth = 14f;

    readonly ExperimentController room;
    readonly Protocol protocol;
    readonly float[] held;

    /// <summary>What this run has found out.</summary>
    public int FoundThisRun { get; private set; }
    public event System.Action<int> Filed;

    public ProtocolStudy(ExperimentController experiment)
    {
        room = experiment;
        protocol = experiment.Protocol;
        held = new float[ProtocolSheet.Count(protocol)];
    }

    /// <summary>What goes for every protocol.</summary>
    public void Tick(float dt)
    {
        if (room.Emotions == null || room.Emotions.Felt == null) return;
        Found("emotion");
        // What pays stirs the subject up, and what calms it is another choice at the same desk.
        float temper = room.Emotions.Scale(EmotionMetric.Aggression);
        Hold("stirs", temper > 1f && room.Agitation > 0.5f, 1f, dt);
        Hold("calm", temper < 1f && room.Agitation > 0.05f, 2.5f, dt);
    }

    /// <summary>Something that has to go on for a while without a break.</summary>
    public void Hold(string id, bool on, float seconds, float dt)
    {
        int i = ProtocolSheet.Place(protocol, id);
        if (i < 0 || ProtocolSheet.Known(protocol, i)) return;
        held[i] = on ? held[i] + dt : 0f;
        if (held[i] >= seconds) File(i);
    }

    /// <summary>The operator has just brought this about.</summary>
    public void Found(string id)
    {
        int i = ProtocolSheet.Place(protocol, id);
        if (i >= 0 && !ProtocolSheet.Known(protocol, i)) File(i);
    }

    void File(int i)
    {
        if (!room.IsRunning || !ResearchProgress.AddFinding(ProtocolSheet.Key(protocol, i))) return;
        FoundThisRun++;
        UiSounds.Teletype();
        var sb = new System.Text.StringBuilder();
        foreach (var (plain, fragment) in ProtocolSheet.Of(protocol).Findings[i].text.Runs) sb.Append(plain ?? fragment.Text);
        room.Screen.Log(Loc.F("FINDING: {0}", sb.ToString()), TerminalScreen.White);
        room.Collect(Worth);
        Filed?.Invoke(i);
    }

    /// <summary>For the terminal: how much of the sheet is filled in.</summary>
    public string Word()
    {
        int known = ProtocolSheet.KnownCount(protocol), all = ProtocolSheet.Count(protocol);
        return known >= all ? $"<color={TerminalScreen.Green}>{known}/{all}</color>" : Loc.F("{0} FOUND", $"{known}/{all}");
    }
}
