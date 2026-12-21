/// <summary>
/// The experiment rooms' scene names, in protocol order (thermal, phonetic, radiological, chemical),
/// and the main menu's. A room is a protocol's chamber; the number in its name is its partner
/// subject, but it holds whichever subject the scheduler picked (Loadout). Leaving a room goes
/// through its RunController.
/// </summary>
public static class ExperimentSceneSwitcher
{
    public static readonly string[] Scenes = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(SubjectCatalog.Protocols, p => p.Scene));

    public const string MenuScene = "MainMenu";
}
