using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Jumps between the experiment rooms with the number keys (1 thermal, 2 phonetic,
/// 3 radiological, 4 chemical), for testing until the facility map exists.
/// </summary>
public class ExperimentSceneSwitcher : MonoBehaviour
{
    public static readonly string[] Scenes =
    {
        "Experiment_939_Thermal", "Experiment_049_Phonetic", "Experiment_650_Radiological", "Experiment_106_Chemical",
    };

    void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null) return;
        var keys = new[] { keyboard.digit1Key, keyboard.digit2Key, keyboard.digit3Key, keyboard.digit4Key };
        for (int i = 0; i < keys.Length; i++)
        {
            if (!keys[i].wasPressedThisFrame || SceneManager.GetActiveScene().name == Scenes[i]) continue;
            if (!Application.CanStreamedLevelBeLoaded(Scenes[i])) { Debug.LogWarning($"{Scenes[i]} is not in the build settings."); continue; }
            var experiment = FindFirstObjectByType<ExperimentController>();
            if (experiment != null) experiment.ArchiveBeforeLeaving();
            SceneManager.LoadScene(Scenes[i]);
        }
    }
}
