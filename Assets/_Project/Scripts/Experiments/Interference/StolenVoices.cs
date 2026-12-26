using UnityEngine;

/// <summary>
/// What SCP-939 says in the voices that it has taken goes with the experiment: somebody who froze calls out of the cold
/// chamber, somebody who burned out of the hot one, and so on. The recordings are VoiceMimicCold, VoiceMimicHot... in the
/// SoundBank (over the intercom, while a run is on) and LineHelloCold, LinePleaseCold... (in its ending, see Ending939).
/// </summary>
public static class StolenVoices
{
    public const string Cold = "Cold", Hot = "Hot", Phonetic = "Phonetic", Rays = "Rays", Gas = "Gas";
    // The air of the chamber that it takes for cold and for hot, in degrees.
    const float Cool = 6f, Warm = 30f;

    static ExperimentController room;
    static int spoken;

    /// <summary>What it has to talk about in that room at this moment, or nothing.</summary>
    public static string About(ExperimentController experiment) => experiment switch
    {
        ThermalExperiment thermal => thermal.Temperature < Cool ? Cold : thermal.Temperature > Warm ? Hot : "",
        PhoneticExperiment _ => Phonetic,
        RadiologicalExperiment _ => Rays,
        ChemicalExperiment _ => Gas,
        _ => "",
    };

    /// <summary>Something for the intercom that fits the room, two times in three; or null, for anything that it says anywhere.</summary>
    public static AudioClip Take(int seed)
    {
        if (seed % 3 == 2) return null;
        if (room == null) room = Object.FindFirstObjectByType<ExperimentController>();
        string about = About(room);
        return about.Length > 0 ? SoundBank.Take("VoiceMimic" + about, spoken++) : null;
    }
}
