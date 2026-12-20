/// <summary>
/// The experiment rooms' scene names, in chamber order (1 thermal, 2 phonetic, 3 radiological,
/// 4 chemical), and the main menu's. Leaving a room goes through its RunController.
/// </summary>
public static class ExperimentSceneSwitcher
{
    public static readonly string[] Scenes =
    {
        "Experiment_939_Thermal", "Experiment_049_Phonetic", "Experiment_650_Radiological", "Experiment_106_Chemical",
    };

    /// <summary>The research-grid node that clears each room (none for the first).</summary>
    public static readonly string[] Clearances = { "", "k_049", "k_650", "k_106" };

    public const string MenuScene = "MainMenu";
}
