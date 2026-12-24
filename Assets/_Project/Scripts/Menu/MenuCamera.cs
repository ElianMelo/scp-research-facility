using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The eyes of the main menu. They stand still wherever they are, and only travel when the menu changes to another
/// place: once, straight, without a sway or a roll, speeding up and slowing down gently, because anything else makes
/// some players ill. With MENU CAMERA on CUT they don't travel at all: the picture goes dark and comes back there.
/// </summary>
[RequireComponent(typeof(Camera))]
public class MenuCamera : MonoBehaviour
{
    [Serializable]
    public struct Station
    {
        public MenuPlace place;
        public Vector3 position;
        public Vector3 euler;
        [Tooltip("Up and down, on a 16:9 screen; a narrower one keeps the width.")]
        public float fov;
    }

    [SerializeField] Station[] stations;

    Camera eye;
    Image black;
    float fov;

    public MenuPlace At { get; private set; }
    public bool Moving { get; private set; }
    public Camera Eye => eye != null ? eye : eye = GetComponent<Camera>();

    public void Configure(Station[] places) => stations = places;

    public Station Of(MenuPlace place) => Array.Find(stations, s => s.place == place);

    void Awake()
    {
        var canvas = FacilityUi.Canvas("MenuFade", 95, transform);
        black = FacilityUi.Stretch(FacilityUi.Panel(canvas, "Black", 0, 0, 0, 0, Color.black, false)).GetComponent<Image>();
    }

    void LateUpdate()
    {
        const float wide = 16f / 9f;
        float up = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
        Eye.fieldOfView = Eye.aspect >= wide ? fov : 2f * Mathf.Atan(up * wide / Eye.aspect) * Mathf.Rad2Deg;
    }

    /// <summary>Stands at a place at once.</summary>
    public void Stand(MenuPlace place)
    {
        var s = Of(place);
        At = place;
        fov = s.fov;
        transform.SetPositionAndRotation(s.position, Quaternion.Euler(s.euler));
        LateUpdate();
    }

    public IEnumerator Go(MenuPlace place)
    {
        var s = Of(place);
        Moving = true;
        if (GameSettings.MenuCuts.On)
        {
            yield return Fade(1f, 0.16f);
            Stand(place);
            yield return Fade(0f, 0.24f);
        }
        else
        {
            float far = Vector3.Distance(transform.position, s.position) + Quaternion.Angle(transform.rotation, Quaternion.Euler(s.euler)) / 45f;
            yield return Travel(s.position, Quaternion.Euler(s.euler), s.fov, Mathf.Clamp(0.65f + far * 0.22f, 0.8f, 1.6f));
        }
        At = place;
        Moving = false;
    }

    /// <summary>To any place, for the way into a photograph.</summary>
    public IEnumerator Travel(Vector3 position, Quaternion rotation, float toFov, float seconds)
    {
        Vector3 from = transform.position;
        Quaternion turned = transform.rotation;
        float wasFov = fov;
        for (float t = 0f; t < 1f;)
        {
            t = Mathf.Min(1f, t + Mathf.Min(Time.unscaledDeltaTime, 0.05f) / seconds);
            float k = t * t * t * (t * (t * 6f - 15f) + 10f);
            transform.SetPositionAndRotation(Vector3.Lerp(from, position, k), Quaternion.Slerp(turned, rotation, k));
            fov = Mathf.Lerp(wasFov, toFov, k);
            yield return null;
        }
    }

    /// <summary>To black (1) or back (0).</summary>
    public IEnumerator Fade(float to, float seconds)
    {
        float from = black.color.a;
        for (float t = 0f; t < 1f;)
        {
            t = Mathf.Min(1f, t + Mathf.Min(Time.unscaledDeltaTime, 0.05f) / seconds);
            black.color = new Color(0f, 0f, 0f, Mathf.Lerp(from, to, t));
            yield return null;
        }
    }
}
