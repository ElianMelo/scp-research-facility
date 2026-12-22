using System;
using UnityEngine;

/// <summary>
/// A row of push zones on one part (a strip of preset buttons, a selector panel) where one is
/// selected at a time. The selected one is lit (ControlGlow); the rest are dim.
/// </summary>
public class ZoneSelector : MonoBehaviour
{
    [SerializeField] PushButton[] zones;
    [SerializeField] string[] names;
    [SerializeField] string title = "SELECT";
    [SerializeField] int selected;

    public event Action<int> Changed;

    public int Selected => selected;
    public string SelectedName => names != null && selected < names.Length ? names[selected] : selected.ToString();
    public int Count => zones?.Length ?? 0;

    public PushButton Zone(int i) => zones[i];
    public PushButton[] Zones => zones;

    public void Configure(string text, PushButton[] buttons, string[] zoneNames)
    {
        title = text;
        zones = buttons;
        names = zoneNames;
        for (int i = 0; i < zones.Length; i++) zones[i].SetLabel($"{title}: {names[i]}");
    }

    void Awake()
    {
        for (int i = 0; i < zones.Length; i++)
        {
            int n = i;
            zones[i].Pressed += () => Select(n, true);
            zones[i].LitBy(() => selected == n ? GlowSignal.On : GlowSignal.Idle);
        }
    }

    public void Select(int value, bool notify)
    {
        selected = Mathf.Clamp(value, 0, zones.Length - 1);
        if (notify) Changed?.Invoke(selected);
    }
}
