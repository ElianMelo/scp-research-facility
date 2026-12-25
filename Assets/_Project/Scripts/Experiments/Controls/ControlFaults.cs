using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The subject spoils the desk (a game addition). While a session runs, now and then a control's
/// contacts go bad: its light turns to stuttering ash (ControlGlow), it does nothing, and the session
/// gathers less data until the operator has brought it back by hand, hitting a button, working a knob,
/// a slider or a switch back and forth (PanelControl.Fail). The more stirred up the subject, the
/// sooner; one more goes at each worse stage of an interference. What stops the experiment and what
/// saves the operator never fails: each room says which of its controls can (ExperimentController.Fallible).
/// </summary>
public class ControlFaults : MonoBehaviour
{
    /// <summary>What a session's data comes down to for each control that is out.</summary>
    const float DataPerFault = 0.7f;
    const int Most = 2;

    [Tooltip("Seconds of running before the first one.")]
    [SerializeField] Vector2 first = new Vector2(20f, 30f);
    [Tooltip("Seconds of running from one being cleared to the next, with the subject calm.")]
    [SerializeField] Vector2 every = new Vector2(28f, 46f);

    ExperimentController experiment;
    OperatorInteraction hands;
    readonly List<PanelControl[]> groups = new List<PanelControl[]>();
    readonly List<PanelControl> broken = new List<PanelControl>();
    AudioSource buzz;
    float wait;
    bool explained;
    int lineAt;

    public int Count => broken.Count;
    /// <summary>What is left of the data rate with the controls that are out.</summary>
    public float DataScale => Mathf.Pow(DataPerFault, broken.Count);

    public void Configure(ExperimentController room) => experiment = room;

    void Start()
    {
        hands = FindFirstObjectByType<OperatorInteraction>();
        foreach (var group in experiment.Fallible) groups.Add(group);
        foreach (var group in groups)
            foreach (var control in group)
                if (control != null) { control.Failed += OnFailed; control.Mended += OnMended; }
        wait = Random.Range(first.x, first.y);
        lineAt = Random.Range(0, 8);
        if (experiment.Interference != null) experiment.Interference.StageChanged += OnStage;
        var go = new GameObject("Audio_BadContact");
        go.transform.SetParent(transform, false);
        buzz = OfficeAmbience.Source(go, 0.85f, 5f);
        buzz.clip = OfficeAudio.BadContact();
        buzz.loop = true;
    }

    void OnDestroy()
    {
        if (experiment != null && experiment.Interference != null) experiment.Interference.StageChanged -= OnStage;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        var interference = experiment.Interference;
        bool quiet = interference == null || !interference.Blocking;
        // In training one fails when it is its turn (TrainingGuide).
        if (!TrainingRun.On && experiment.IsRunning && quiet && broken.Count < (experiment.Agitation > 0.6f ? Most : 1))
        {
            float drills = Mathf.Clamp(ResearchProgress.Stat(UpgradeStat.InterferenceTolerance), 0f, 0.7f);
            wait -= dt * (1f + experiment.Agitation * 0.9f) * (1f - drills * 0.6f);
            if (wait <= 0f) Trigger();
        }

        PanelControl near = null;
        foreach (var control in broken)
        {
            control.Neglect(dt);
            if (control.TryGetComponent<ControlGlow>(out var glow)) control.Twitch(Mathf.InverseLerp(0.7f, 1.15f, glow.Shown));
            if (near == null || control == hands?.Hovered) near = control;
        }
        // One bad contact is heard at a time: the one under the hand, or else the oldest.
        float volume = 0f;
        if (near != null && !experiment.ContainmentLost)
        {
            buzz.transform.position = near.HandPoint;
            float bright = near.TryGetComponent<ControlGlow>(out var glow) ? glow.Shown : 0.5f;
            volume = 0.05f + 0.3f * Mathf.Clamp01(bright);
            if (!buzz.isPlaying) buzz.Play();
        }
        buzz.volume = Mathf.MoveTowards(buzz.volume, volume, dt * 3f);
        if (buzz.volume <= 0f && buzz.isPlaying) buzz.Stop();
    }

    void OnStage(Anomaly anomaly, int stage)
    {
        if (stage >= 2 && !TrainingRun.On) Trigger();
    }

    /// <summary>Spoils one of the controls that can fail now; false when there is none.</summary>
    public bool Trigger()
    {
        if (experiment.ContainmentLost || broken.Count >= Most) return false;
        var open = groups.FindAll(g => System.Array.Exists(g, CanFail));
        if (open.Count == 0) return false;
        var fit = System.Array.FindAll(open[Random.Range(0, open.Count)], CanFail);
        // Of a row of keys, rather the one in use.
        var lit = System.Array.Find(fit, c => c.Signal != null && c.Signal().Level >= GlowSignal.On);
        (lit != null && Random.value < 0.5f ? lit : fit[Random.Range(0, fit.Length)]).Fail();
        return true;
    }

    bool CanFail(PanelControl control) => control != null && !control.Sealed && !control.Faulty && (hands == null || hands.Grabbed != control);

    void OnFailed(PanelControl control)
    {
        broken.Add(control);
        wait = Random.Range(every.x, every.y);
        OfficeAmbience.At(control.HandPoint, OfficeAudio.LampPop(), 0.5f, Random.Range(1.1f, 1.35f), 6f);
        var lines = experiment.Profile.FaultLines;
        if (lines.Length > 0) experiment.Screen.Log(Loc.F(lines[lineAt++ % lines.Length], control.Name), TerminalScreen.Amber);
        experiment.Screen.Log(Loc.F("FAULT: {0}. No contact.", control.Name), TerminalScreen.Red);
        if (explained) return;
        explained = true;
        experiment.Screen.Log(control is PushButton ? "Hit it until the contact holds." : "Work it back and forth until the contact holds.", TerminalScreen.White);
    }

    void OnMended(PanelControl control)
    {
        broken.Remove(control);
        if (control.Sealed) return;
        OfficeAmbience.At(control.HandPoint, OfficeAudio.Latch(), 0.6f, 1.25f, 6f);
        experiment.Screen.Log(Loc.F("{0}: contact restored.", control.Name), TerminalScreen.Green);
    }

    /// <summary>What the operator has to do about it, for the terminal; null with nothing out.</summary>
    public string Objective()
    {
        if (broken.Count == 0) return null;
        var control = broken[0];
        return $"<color={TerminalScreen.Amber}>> {Loc.T("FAULT")}{Loc.Colon}{control.Name}. {Loc.T(control is PushButton ? "HIT IT until it lights" : "WORK IT back and forth")} {TerminalScreen.Meter(control.Contact, 10, TerminalScreen.Amber)}</color>";
    }
}
