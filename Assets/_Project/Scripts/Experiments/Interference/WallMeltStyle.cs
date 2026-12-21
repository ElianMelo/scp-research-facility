using UnityEngine;

/// <summary>
/// The look of the back wall's melt (the WallMelt shader), chosen for the subject the room loads
/// with: SCP-106's corrosion is black rot with a rusted halo; SCP-939's amnestic breath makes the
/// wall seem to bleed and run red. No other subject's interferences melt the wall. It runs ahead of
/// the default script order, so the look is set before ControlRoomAnomalyFx takes its own copy of
/// the material in its Awake.
/// </summary>
[DefaultExecutionOrder(-500)]
[RequireComponent(typeof(Renderer))]
public class WallMeltStyle : MonoBehaviour
{
    [Tooltip("SCP-939: the wall seems to bleed and run.")]
    [SerializeField] Material bleed;
    [Tooltip("SCP-106: black mucus eating through the wall.")]
    [SerializeField] Material rot;

    public void Configure(Material bleedLook, Material rotLook)
    {
        bleed = bleedLook; rot = rotLook;
    }

    void Awake()
    {
        var experiment = FindFirstObjectByType<ExperimentController>(FindObjectsInactive.Include);
        // Before the room's own Awake this is the scheduler's pick (Loadout).
        var subject = experiment != null ? experiment.Profile.Id : SubjectId.Scp939;
        var look = subject == SubjectId.Scp106 ? rot : bleed;
        if (look != null) GetComponent<Renderer>().sharedMaterial = look;
    }
}
