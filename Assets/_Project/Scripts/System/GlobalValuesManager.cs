using UnityEngine;

public class GlobalValuesManager : MonoBehaviour
{
    public static GlobalValuesManager Instance;

    // Knowledge is the facility's research total: it outlives any one scene, so moving between
    // experiment rooms (each with its own System) keeps it.
    private static float knowledge = 0f;
    private float battery = 0f;
    private float maxBattery = 10f;

    public float Knowledge => knowledge;
    public static float TotalKnowledge => knowledge;
    public float Battery => battery;
    public float MaxBattery => maxBattery;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession() => knowledge = 0f;

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        ResetBattery();
        InterfaceManager.Instance.UpdateKnowledge(knowledge);
    }

    public void AddKnowledge(float amount)
    {
        knowledge += amount;
        InterfaceManager.Instance.UpdateKnowledge(knowledge);
    }

    public bool AttemptRemoveKnowledge(float amount)
    {
        if (amount > knowledge)
        {
            //SoundManager.Instance.UINoFounds();
            return false;
        }
        knowledge -= amount;
        InterfaceManager.Instance.UpdateKnowledge(knowledge);
        return true;
    }

    public void AddBattery(float amount)
    {
        battery += amount;
        InterfaceManager.Instance.UpdateBattery(knowledge);
    }

    public void ResetBattery()
    {
        battery = maxBattery;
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
