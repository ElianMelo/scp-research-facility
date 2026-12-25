using UnityEngine;

/// <summary>
/// A training run: SCP-939 in the thermal room with the first tools, whatever the player has by now, and somebody who
/// says what to do and waits until it is done (TrainingGuide). Everything happens on an empty record that is thrown away
/// (ResearchProgress.Rehearse), the power holds, nothing comes by itself and nothing can kill the operator, so all of
/// it can be tried. A new player's first order opens as one by itself; it is pinned to the case board for good.
/// The first one that is gone through to its end is paid for, with enough for a first upgrade.
/// </summary>
public static class TrainingRun
{
    /// <summary>What the first one pays: enough for one of the cheapest upgrades (130 to 150), not for two.</summary>
    public const int Pay = 220;

    /// <summary>The room that is open, or about to be, is a training run.</summary>
    public static bool On { get; private set; }
    /// <summary>It came by itself, in place of the run that was ordered: whoever leaves it gets that one.</summary>
    public static bool InPlaceOfARun { get; private set; }

    /// <summary>Nobody has run anything here yet, or been through this, and the tutorial isn't switched off.</summary>
    public static bool Due => GameSettings.Tutorial && ResearchProgress.Runs == 0 && !ResearchProgress.TrainingSeen;

    public static string Scene => SubjectCatalog.Of(Protocol.Thermal).Scene;

    static SubjectId? chosen;
    static Affliction forced;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => On = InPlaceOfARun = false;

    /// <summary>Right before its scene is loaded: the room reads all of this as it wakes.</summary>
    public static void Begin(bool inPlaceOfARun)
    {
        if (On) return;
        On = true;
        InPlaceOfARun = inPlaceOfARun;
        chosen = Loadout.Chosen;
        Loadout.Chosen = SubjectId.Scp939;
        // Running paint can't be taken for a sign on the station's wall, as frost, heat or damp could, and hides nothing.
        forced = RoomAfflictions.Forced;
        RoomAfflictions.Forced = Affliction.Melt;
        ResearchProgress.Rehearse();
    }

    /// <summary>
    /// Files it with the facility's own record, of which look can read what it needs; the room, which goes on behind
    /// the report, stays on the empty one. Returns what it pays.
    /// </summary>
    public static int File(bool done, System.Action look = null)
    {
        ResearchProgress.EndRehearsal();
        int paid = ResearchProgress.FileTraining(done, Pay);
        look?.Invoke();
        ResearchProgress.Rehearse();
        return paid;
    }

    /// <summary>The room is left, whichever way.</summary>
    public static void End()
    {
        if (!On) return;
        On = InPlaceOfARun = false;
        Loadout.Chosen = chosen;
        RoomAfflictions.Forced = forced;
        ResearchProgress.EndRehearsal();
    }
}
