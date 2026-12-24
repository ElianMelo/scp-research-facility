using UnityEngine;

/// <summary>
/// The facility's numbers for the run's card (KnowledgeCard): knowledge, kept by ResearchProgress across rooms,
/// runs and sessions of the game, and the desk's power for this run, whose capacity grows with
/// the research grid's power upgrades.
/// </summary>
public class GlobalValuesManager : MonoBehaviour
{
    public static GlobalValuesManager Instance;

    /// <summary>Seconds of session time a run has before any power upgrade.</summary>
    public const float BasePower = 60f;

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
        ResetBattery();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void AddKnowledge(float amount) => ResearchProgress.AddKnowledge(amount);

    public bool AttemptRemoveKnowledge(float amount) => ResearchProgress.TrySpend(amount);

    public void AddBattery(float amount)
    {
        battery = Mathf.Min(MaxBattery, battery + amount);
    }

    public void ResetBattery()
    {
        battery = MaxBattery;
    }

    public bool RemoveBattery(float amount)
    {
        battery -= amount;
        if(battery <= 0) battery = 0;
        return true;
    }
}
