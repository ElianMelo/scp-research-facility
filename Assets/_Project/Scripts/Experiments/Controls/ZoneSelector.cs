using System;
using UnityEngine;

/// <summary>
/// A row of push zones on one part (a strip of preset buttons, a selector panel) where one is
/// selected at a time. A small lamp moves to the selected zone.
/// </summary>
public class ZoneSelector : MonoBehaviour
{
    [SerializeField] PushButton[] zones;
    [SerializeField] string[] names;
    [SerializeField] string title = "SELECT";
    [SerializeField] int selected;
    [Tooltip("Moved over the selected zone.")]
    [SerializeField] Transform marker;
    [SerializeField] Vector3 markerOffset;

    public event Action<int> Changed;

    public int Selected => selected;
    public string SelectedName => names != null && selected < names.Length ? names[selected] : selected.ToString();
    public int Count => zones?.Length ?? 0;

    public PushButton Zone(int i) => zones[i];

    public void Configure(string text, PushButton[] buttons, string[] zoneNames, Transform lamp, Vector3 lampOffset)
    {
        title = text;
        zones = buttons;
        names = zoneNames;
        marker = lamp;
        markerOffset = lampOffset;
        for (int i = 0; i < zones.Length; i++) zones[i].SetLabel($"{title}: {names[i]}");
        MoveMarker();
    }

    void Awake()
    {
        for (int i = 0; i < zones.Length; i++)
        {
            int n = i;
            zones[i].Pressed += () => Select(n, true);
        }
        MoveMarker();
    }

    public void Select(int value, bool notify)
    {
        selected = Mathf.Clamp(value, 0, zones.Length - 1);
        MoveMarker();
        if (notify) Changed?.Invoke(selected);
    }

    void MoveMarker()
    {
        if (marker == null || zones == null || zones.Length == 0 || zones[selected] == null) return;
        marker.position = zones[selected].transform.TransformPoint(zones[selected].GetComponent<BoxCollider>().center) + markerOffset;
    }
}
