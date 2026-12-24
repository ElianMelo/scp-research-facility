using UnityEngine;

/// <summary>
/// Who is out in the hall behind the menu's window. One of the subjects that the player is cleared for stands far down
/// it, hardly to be made out under a lamp that is failing. It is never seen to move: it has only moved when the eyes
/// come back from somewhere else, and now and then there is nobody. Nothing it does is sudden, and it never gets in.
/// </summary>
public class MenuGuest : MonoBehaviour
{
    [Tooltip("One stand of each subject, by SubjectId: whoever is on it looks along its +Z.")]
    [SerializeField] GameObject[] subjects;
    [Tooltip("Where it may stand, the furthest first.")]
    [SerializeField] Transform[] places;
    [SerializeField] Light lamp;
    [SerializeField] Renderer tube;

    int place, who = -1;
    float bright, level = 1f, stutterUntil, nextStutter;
    MaterialPropertyBlock block;

    public void Configure(GameObject[] models, Transform[] spots, Light hall, Renderer glass) { subjects = models; places = spots; lamp = hall; tube = glass; }

    void Awake()
    {
        block = new MaterialPropertyBlock();
        if (lamp != null) bright = lamp.intensity;
        nextStutter = Time.unscaledTime + Random.Range(2f, 5f);
        // The one that was seen last, if a run has just ended.
        who = Loadout.Chosen.HasValue ? (int)Loadout.Chosen.Value : Cleared();
        Stand();
    }

    static int Cleared()
    {
        for (int k = 0; k < 12; k++)
        {
            int i = Random.Range(0, SubjectCatalog.SubjectCount);
            if (SubjectCatalog.Cleared((SubjectId)i)) return i;
        }
        return 0;
    }

    /// <summary>Nobody is looking down the hall: it may be somewhere else when they do again.</summary>
    public void Unseen()
    {
        int before = place;
        place = Random.value < 0.2f ? -1 : Random.Range(0, places.Length);
        if (place == before) place = (place + 1) % places.Length;
        if (Random.value < 0.3f) who = Cleared();
        Stand();
    }

    void Stand()
    {
        for (int i = 0; i < subjects.Length; i++)
        {
            if (subjects[i] == null) continue;
            bool here = i == who && place >= 0;
            subjects[i].SetActive(here);
            if (!here) continue;
            subjects[i].transform.SetPositionAndRotation(places[place].position, places[place].rotation);
        }
    }

    void Update()
    {
        if (lamp == null) return;
        float t = Time.unscaledTime;
        if (GameSettings.CalmLights.On) level = Mathf.MoveTowards(level, 0.8f + 0.2f * Mathf.Sin(t * 0.7f), Time.unscaledDeltaTime);
        else if (t < stutterUntil) { if (Random.value < Time.unscaledDeltaTime * 16f) level = Random.Range(0.08f, 1f); }
        else
        {
            level = Mathf.MoveTowards(level, 1f, Time.unscaledDeltaTime * 5f);
            if (t > nextStutter) { stutterUntil = t + Random.Range(0.15f, 0.7f); nextStutter = stutterUntil + Random.Range(2.5f, 11f); }
        }
        lamp.intensity = bright * level;
        if (tube == null) return;
        tube.GetPropertyBlock(block);
        block.SetColor("_BaseColor", new Color(0.75f, 0.95f, 0.88f) * (1.6f * level + 0.02f));
        tube.SetPropertyBlock(block);
    }
}
