using UnityEngine;

/// <summary>
/// The monitor's warning that the subject is about to break out. At 100 % agitation the run is lost at that moment
/// (ExperimentController), so whoever has their eyes on a control has to hear it coming: a dry buzz from the monitor once the
/// bar is red, seldom at first and quicker the nearer it gets. It is quiet as soon as the agitation comes down.
/// </summary>
public class BrinkAlarm : MonoBehaviour
{
    ExperimentController experiment;
    AudioSource source;
    float next, last;

    public void Configure(ExperimentController room) => experiment = room;

    void Update()
    {
        if (experiment == null || experiment.Screen == null) return;
        float brink = experiment.Brink;
        // While it is being calmed there is nothing more to be said.
        bool rises = brink > 0f && brink >= last - 1e-4f;
        last = brink;
        if (!rises || Time.time < next) return;
        // In training it can stay at the top for as long as it takes to read what to do.
        if (TrainingRun.On) brink = Mathf.Min(brink, 0.3f);
        if (source == null) source = Voice();
        next = Time.time + Mathf.Lerp(0.95f, 0.24f, Mathf.Sqrt(brink));
        source.pitch = Mathf.Lerp(0.86f, 1.12f, brink);
        source.PlayOneShot(AnomalyAudio.Buzzer(), Mathf.Lerp(0.16f, 0.42f, brink));
    }

    AudioSource Voice()
    {
        var glass = experiment.Screen.Glass;
        var go = new GameObject("Brink alarm");
        go.transform.SetParent(transform, false);
        go.transform.position = glass != null ? glass.bounds.center : experiment.Screen.transform.position;
        var s = go.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.spatialBlend = 0.8f;
        s.minDistance = 0.8f;
        s.maxDistance = 9f;
        s.dopplerLevel = 0f;
        return AudioBuses.Route(s, AudioBus.Effects);
    }
}
