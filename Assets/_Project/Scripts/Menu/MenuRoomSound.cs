using UnityEngine;

/// <summary>What is heard in the menu's room: its hum, the draught in the hall, the tube, and far away, seldom, the building.</summary>
public class MenuRoomSound : MonoBehaviour
{
    [SerializeField] Transform hall, tube, machine;
    AudioSource far;
    float next;

    public void Configure(Transform window, Transform television, Transform mainframe) { hall = window; tube = television; machine = mainframe; }

    void Start()
    {
        Loop("Room", transform, OfficeAudio.RoomTone(), 0.5f, 0f, 20f);
        Loop("Hall", hall, OfficeAudio.HallWind(), 0.4f, 0.6f, 9f);
        Loop("Tube", tube, AnomalyAudio.Hum(), 0.05f, 0.9f, 4f);
        Loop("Machine", machine, OfficeAudio.Fan(), 0.35f, 0.95f, 5f);
        far = OfficeAmbience.Source(new GameObject("Audio_Far"), 0.85f, 30f);
        AudioBuses.Route(far, AudioBus.Ambience);
        far.volume = 1f;
        far.transform.SetParent(transform, false);
        next = Time.unscaledTime + 7f;
    }

    void Loop(string name, Transform at, AudioClip clip, float volume, float spatial, float reach)
    {
        var a = OfficeAmbience.Source(new GameObject("Audio_" + name), spatial, reach);
        AudioBuses.Route(a, AudioBus.Ambience);
        a.transform.SetParent(transform, false);
        a.transform.position = at.position;
        a.clip = clip;
        a.loop = true;
        a.volume = volume;
        a.Play();
    }

    void Update()
    {
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + Random.Range(11f, 26f);
        far.transform.position = hall.position + new Vector3(Random.Range(-6f, 6f), Random.Range(-1f, 1f), Random.Range(4f, 12f));
        int kind = Random.Range(0, 4);
        far.pitch = Random.Range(0.85f, 1.05f);
        far.PlayOneShot(kind == 0 ? OfficeAudio.Groan(Random.Range(0, 3)) : kind == 1 ? OfficeAudio.Knock(Random.Range(0, 3)) : OfficeAudio.Pipe(Random.Range(0, 3)), Random.Range(0.25f, 0.5f));
    }
}
