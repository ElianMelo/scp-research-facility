using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Esc returns to the main menu; the number keys jump between experiment rooms (1 thermal,
/// 2 phonetic, 3 radiological, 4 chemical). A session in progress is archived first.
/// </summary>
public class ExperimentSceneSwitcher : MonoBehaviour
{
    public static readonly string[] Scenes =
    {
        "Experiment_939_Thermal", "Experiment_049_Phonetic", "Experiment_650_Radiological", "Experiment_106_Chemical",
    };

    public const string MenuScene = "MainMenu";

    void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null) return;
        if (keyboard.escapeKey.wasPressedThisFrame && Application.CanStreamedLevelBeLoaded(MenuScene))
        {
            Leave(MenuScene);
            return;
        }
        var keys = new[] { keyboard.digit1Key, keyboard.digit2Key, keyboard.digit3Key, keyboard.digit4Key };
        for (int i = 0; i < keys.Length; i++)
        {
            if (!keys[i].wasPressedThisFrame || SceneManager.GetActiveScene().name == Scenes[i]) continue;
            if (!Application.CanStreamedLevelBeLoaded(Scenes[i])) { Debug.LogWarning($"{Scenes[i]} is not in the build settings."); continue; }
            Leave(Scenes[i]);
            return;
        }
    }

    static void Leave(string scene)
    {
        var experiment = FindFirstObjectByType<ExperimentController>();
        if (experiment != null) experiment.ArchiveBeforeLeaving();
        SceneManager.LoadScene(scene);
    }
}
