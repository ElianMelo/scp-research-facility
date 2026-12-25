using UnityEngine;
using UnityEngine.UI;

/// <summary>What a step of the training is about: something in the room, a line on the monitor, or a card on the screen.</summary>
public class TrainingMark
{
    readonly Collider touch;
    readonly Renderer thing;
    readonly RectTransform card;
    readonly TerminalScreen terminal;
    readonly TerminalScreen.Spot spot;
    static readonly Vector3[] corners = new Vector3[8];

    public TrainingMark(PanelControl control) { touch = control != null ? control.GetComponent<Collider>() : null; }
    public TrainingMark(Renderer solid) { thing = solid; }
    public TrainingMark(RectTransform onScreen) { card = onScreen; }
    public TrainingMark(TerminalScreen screen, TerminalScreen.Spot line) { terminal = screen; spot = line; }

    /// <summary>It is drawn over the room, so it can't be looked for.</summary>
    public bool Flat => card != null;

    /// <summary>
    /// The frame round it on the screen, in pixels; false when it isn't in front of the eyes, and then only which way it is
    /// (to: right and up, in degrees off the middle of the view).
    /// </summary>
    public bool Frame(Camera eye, out Rect frame, out Vector2 to)
    {
        frame = default;
        to = Vector2.zero;
        int n;
        if (card != null)
        {
            card.GetWorldCorners(corners);
            frame = Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
            return true;
        }
        if (terminal != null)
        {
            if (!terminal.Find(spot, corners)) return false;
            n = 4;
        }
        else
        {
            if (touch == null && thing == null) return false;
            var b = touch != null ? touch.bounds : thing.bounds;
            for (int i = 0; i < 8; i++) corners[i] = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) * 0.5f - 1));
            n = 8;
        }
        Vector3 middle = Vector3.zero;
        Vector2 least = Vector2.one * float.MaxValue, most = Vector2.one * float.MinValue;
        bool ahead = true;
        for (int i = 0; i < n; i++)
        {
            middle += corners[i] / n;
            var p = eye.WorldToScreenPoint(corners[i]);
            ahead &= p.z > 0.05f;
            least = Vector2.Min(least, p);
            most = Vector2.Max(most, p);
        }
        var local = eye.transform.InverseTransformPoint(middle);
        to = new Vector2(Mathf.Atan2(local.x, local.z), Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude)) * Mathf.Rad2Deg;
        if (!ahead) return false;
        frame = Rect.MinMaxRect(least.x, least.y, most.x, most.y);
        var at = frame.center;
        return at.x > Screen.width * 0.02f && at.x < Screen.width * 0.98f && at.y > Screen.height * 0.04f && at.y < Screen.height * 0.98f;
    }
}

/// <summary>
/// Shows what the training is about: four corners round it, which close in on it when it is new and breathe a little, or,
/// while it is out of the view, arrows round the middle that point the way. Never a word, and it never turns the view.
/// </summary>
public class TrainingMarker
{
    const float Arm = 20f, Thick = 4f, Round = 170f;

    readonly RectTransform canvas, frame, arrow;
    readonly RectTransform[] sides = new RectTransform[8];
    readonly CanvasGroup frameFade, arrowFade;
    readonly CanvasGroup[] heads = new CanvasGroup[3];
    Rect at;
    TrainingMark last;
    float age;

    /// <summary>What is marked is in the middle of the view.</summary>
    public bool Aimed { get; private set; }

    public TrainingMarker(RectTransform on)
    {
        canvas = on;
        frame = Holder("Marker", out frameFade);
        for (int i = 0; i < 8; i++)
        {
            bool flat = i % 2 == 0;
            var side = FacilityUi.Panel(frame, "Corner", 0, 0, flat ? Arm : Thick, flat ? Thick : Arm, FacilityUi.Amber, false);
            side.pivot = side.anchorMin = side.anchorMax = new Vector2(i / 2 % 2, i / 4);
            side.anchoredPosition = Vector2.zero;
            Dark(side);
            sides[i] = side;
        }
        arrow = Holder("Pointer", out arrowFade);
        for (int i = 0; i < 3; i++)
        {
            var head = Holder("Head", out heads[i]);
            head.SetParent(arrow, false);
            head.anchorMin = head.anchorMax = new Vector2(0.5f, 0.5f);
            head.anchoredPosition = new Vector2(Round + i * 17f, 0f);
            for (int s = -1; s <= 1; s += 2)
            {
                var stroke = FacilityUi.Panel(head, "Stroke", 0, 0, 24f, 5f, FacilityUi.Amber, false);
                stroke.anchorMin = stroke.anchorMax = new Vector2(0.5f, 0.5f);
                stroke.pivot = new Vector2(1f, 0.5f);
                stroke.anchoredPosition = Vector2.zero;
                stroke.localRotation = Quaternion.Euler(0f, 0f, s * 42f);
                Dark(stroke);
            }
        }
        // Under the card.
        arrow.SetAsFirstSibling();
        frame.SetAsFirstSibling();
    }

    /// <summary>So that it can be told from what is bright behind it.</summary>
    static void Dark(RectTransform on)
    {
        var shade = on.gameObject.AddComponent<Outline>();
        shade.effectColor = new Color(0f, 0f, 0f, 0.55f);
        shade.effectDistance = new Vector2(1.5f, -1.5f);
    }

    RectTransform Holder(string name, out CanvasGroup fade)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(canvas, false);
        rt.gameObject.layer = 5;
        rt.anchorMin = rt.anchorMax = Vector2.zero;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = Vector2.zero;
        fade = rt.gameObject.AddComponent<CanvasGroup>();
        fade.alpha = 0f;
        fade.blocksRaycasts = false;
        return rt;
    }

    public void Tick(TrainingMark mark, Camera eye, float dt)
    {
        if (mark != last) { last = mark; age = 0f; }
        age += dt;
        bool there = false, away = false;
        Aimed = false;
        if (mark != null && eye != null)
        {
            there = mark.Frame(eye, out var box, out var to);
            float unit = canvas.lossyScale.x;
            if (there)
            {
                // It comes in from outside, and then only breathes.
                float closing = 60f * Mathf.Exp(-age * 7f), breath = GameSettings.CalmLights.On ? 0f : 3f * Mathf.Sin(Time.unscaledTime * 5f), pad = (mark.Flat ? 7f : 12f) + closing + breath;
                var want = Rect.MinMaxRect(box.xMin / unit - pad, box.yMin / unit - pad, box.xMax / unit + pad, box.yMax / unit + pad);
                const float least = 54f;
                if (want.width < least) { want.x -= (least - want.width) * 0.5f; want.width = least; }
                if (want.height < least * 0.8f) { want.y -= (least * 0.8f - want.height) * 0.5f; want.height = least * 0.8f; }
                // What is larger than the view has its corners at the view's edge.
                var all = canvas.rect.size;
                at = Rect.MinMaxRect(Mathf.Max(want.xMin, 10f), Mathf.Max(want.yMin, 10f), Mathf.Min(want.xMax, all.x - 10f), Mathf.Min(want.yMax, all.y - 10f));
                frame.anchoredPosition = at.center;
                frame.sizeDelta = at.size;
                var middle = all * 0.5f;
                Aimed = !mark.Flat && middle.x > want.xMin - 24f && middle.x < want.xMax + 24f && middle.y > want.yMin - 24f && middle.y < want.yMax + 24f;
            }
            else if (to != Vector2.zero)
            {
                away = true;
                // Right behind the back there is no up or down to it.
                if (Mathf.Abs(to.x) > 90f) to.y *= 0.3f;
                arrow.anchoredPosition = canvas.rect.size * 0.5f;
                arrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg);
                for (int i = 0; i < 3; i++) heads[i].alpha = GameSettings.CalmLights.On ? 0.9f : 0.25f + 0.75f * Mathf.Clamp01(Mathf.Sin(Time.unscaledTime * 6f - i * 0.9f));
            }
        }
        frameFade.alpha = Mathf.MoveTowards(frameFade.alpha, there ? 1f : 0f, dt * 7f);
        arrowFade.alpha = Mathf.MoveTowards(arrowFade.alpha, away ? 1f : 0f, dt * 7f);
    }
}
