using System;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// Somebody who stands in the control room and is only to be seen in what mirrors it: the black water on the
/// floor (RoomFlood) and a window that looks into the room from behind (WrongWindow). It is a copy of the subject on
/// a layer that the operator's own eyes don't draw. It changes places only while neither it nor its image is in view, each
/// time a little nearer, and never comes into view at once.
/// </summary>
public class UnseenGuest : MonoBehaviour
{
    ExperimentController experiment;
    Office office;
    Camera eye;
    OperatorInteraction view;
    OperatorWalk walk;
    StaringFigure figure;
    Vector3 place;
    float unseen, nextMove;
    int moves;
    bool failed, atChair;

    /// <summary>What the operator can't see and mirrors can; -1 if the project has no layer to spare.</summary>
    public int Layer { get; private set; } = -1;
    /// <summary>What mirrors it now: the water, and a window.</summary>
    public bool InWater { get; set; }
    public bool InWindow { get; set; }
    bool Wanted => InWater || InWindow;
    /// <summary>The height of the water it is mirrored in (m).</summary>
    public float Water { get; set; }
    /// <summary>It is to stand right behind the chair: the window shows it there.</summary>
    public bool AtChair { get => atChair; set { if (atChair != value) nextMove = 0f; atChair = value; } }
    /// <summary>The window that shows it is in view.</summary>
    public bool Watched { get; set; }
    /// <summary>Where it stands, if it does.</summary>
    public Vector3? Standing => figure != null && figure.Visible ? place : (Vector3?)null;
    /// <summary>It has gone from one place to another while nobody saw it.</summary>
    public event Action<Vector3, Vector3> Moved;

    public void Configure(ExperimentController room, Office layout, Camera sees)
    {
        experiment = room; office = layout; eye = sees;
        view = eye != null ? eye.GetComponent<OperatorInteraction>() : null;
        // The highest one free is the shadows' on the wall (WallFigure).
        int free = 0;
        for (int i = 31; i >= 8 && Layer < 0; i--)
            if (string.IsNullOrEmpty(LayerMask.LayerToName(i)) && ++free == 2) Layer = i;
        if (Layer >= 0 && eye != null) eye.cullingMask &= ~(1 << Layer);
    }

    bool Prepare()
    {
        if (figure != null) return true;
        if (failed || Layer < 0 || experiment == null || experiment.Subject == null || view == null) return false;
        walk = FindFirstObjectByType<OperatorWalk>();
        failed = walk == null;
        if (failed) return false;
        figure = StaringFigure.Copy(experiment.Subject, transform, Layer, 3u);
        // The lamps of the room light it, and it throws no shadow in it.
        foreach (var r in figure.Root.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        figure.Visible = false;
        return true;
    }

    /// <summary>Whether it could be seen where it is: it, or its image in the water.</summary>
    bool Seen(Vector3 at)
    {
        if (Watched) return true;
        for (float y = 0.3f; y < 2f; y += 0.55f)
        {
            var v = eye.WorldToViewportPoint(new Vector3(at.x, 2f * Water - y, at.z));
            if (v.z > 0f && v.x > -0.08f && v.x < 1.08f && v.y > -0.08f && v.y < 1.08f) return true;
        }
        return false;
    }

    void LateUpdate()
    {
        if (!Wanted && (figure == null || !figure.Visible)) { moves = 0; return; }
        if (!Prepare()) return;
        float t = Time.time;
        bool here = figure.Visible;
        unseen = here && Seen(place) ? 0f : unseen + Time.deltaTime;
        if (!Wanted) { figure.Visible = false; return; }
        if (unseen > (here ? 1.2f : 0f) && t >= nextMove && Find(out var to))
        {
            var from = here ? place : to + (to - view.Feet).normalized * 1.4f;
            place = to;
            moves++;
            nextMove = t + Random.Range(7f, 12f);
            figure.Visible = true;
            figure.Place(to);
            figure.Face(view.Feet + Vector3.up * 1.2f);
            Moved?.Invoke(from, to);
        }
        // It looks at them; the statue has nothing to look with, and is never seen to turn.
        if (figure.Visible && figure.Moves) figure.Stare(eye.transform.position, 0.85f);
    }

    bool Find(out Vector3 at)
    {
        at = Vector3.zero;
        var seat = view.HomePosition;
        var ahead = Vector3.ProjectOnPlane(view.HomeRotation * Vector3.forward, Vector3.up).normalized;
        if (AtChair)
        {
            float side = Random.value < 0.5f ? -1f : 1f;
            at = new Vector3(seat.x, 0f, seat.z) - ahead * 0.62f + Vector3.Cross(Vector3.up, ahead) * side * 0.46f;
            return !Watched && !Seen(at);
        }
        float best = 0f, far = Mathf.Lerp(3.4f, 1.7f, moves / 4f);
        for (int k = 0; k < 40; k++)
        {
            float a = Random.Range(-170f, 170f);
            var way = Quaternion.Euler(0f, a, 0f) * Vector3.ProjectOnPlane(eye.transform.forward, Vector3.up).normalized;
            var p = view.Feet + way * Random.Range(1.25f, far);
            if (!office.Inside(new Vector2(p.x, p.z), 0.32f) || !(walk.Near(p, 0.25f) is Vector3 q) || Seen(q)) continue;
            // Somewhere the operator will turn to: past the edge of the view, and with water before it.
            float score = 1f - Mathf.Abs(Mathf.Abs(a) - 75f) / 180f + Random.value * 0.4f - (HallStalker.Clear(eye.transform.position, q + Vector3.up * 0.7f) ? 0f : 0.5f);
            if (score <= best) continue;
            best = score; at = q;
        }
        return best > 0f;
    }
}
