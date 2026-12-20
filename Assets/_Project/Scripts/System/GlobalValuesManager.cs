using UnityEngine;

/// <summary>
/// The facility's numbers for the room's HUD: knowledge, kept by ResearchProgress across rooms,
/// runs and sessions of the game, and the desk's power for this run, whose capacity grows with
/// the research grid's power upgrades.
/// </summary>
public class GlobalValuesManager : MonoBehaviour
{
    public static GlobalValuesManager Instance;

    /// <summary>Seconds of session time a run has before any power upgrade.</summary>
    public const float BasePower = 30f;

    private float battery = 0f;

    public float Knowledge => ResearchProgress.Knowledge;
    public static float TotalKnowledge => ResearchProgress.Knowledge;
    public float Battery => battery;
    public float MaxBattery => BasePower + ResearchProgress.Stat(UpgradeStat.PowerSeconds);

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        ResearchProgress.Changed += OnProgressChanged;
        ResetBattery();
        InterfaceManager.Instance.UpdateKnowledge(Knowledge);
    }

    private void OnDestroy()
    {
        ResearchProgress.Changed -= OnProgressChanged;
        if (Instance == this) Instance = null;
    }

    private void OnProgressChanged()
    {
        if (InterfaceManager.Instance != null) InterfaceManager.Instance.UpdateKnowledge(Knowledge);
    }

    public void AddKnowledge(float amount) => ResearchProgress.AddKnowledge(amount);

    public bool AttemptRemoveKnowledge(float amount) => ResearchProgress.TrySpend(amount);

    public void AddBattery(float amount)
    {
        battery = Mathf.Min(MaxBattery, battery + amount);
        InterfaceManager.Instance.UpdateBattery(battery);
    }

    public void ResetBattery()
    {
        battery = MaxBattery;
        InterfaceManager.Instance.UpdateBattery(battery);
    }

    public bool RemoveBattery(float amount)
    {
        battery -= amount;
        if(battery <= 0) battery = 0;
        InterfaceManager.Instance.UpdateBattery(battery);
        return true;
    }
}
