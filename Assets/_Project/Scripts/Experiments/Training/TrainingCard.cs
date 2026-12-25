using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The card along the bottom of the view that says what to do next in a training run: the chapter and how far along it
/// is, a few words on why, and on a strip of its own the one thing to do now, which fills up as it is being done and turns
/// bright with a tick when it is. It lies under the monitor's glass, clear of the readings, and makes room for the folder.
/// </summary>
public class TrainingCard
{
    /// <summary>What it is said in: as usual, something to be put right first, or what would have been the end.</summary>
    public enum Tone { Plain, Repair, Danger }

    const float Widest = 1240f, Margin = 18f, Pad = 24f, StripHigh = 48f, BodyAt = 50f, BodySize = 28f;
    static readonly Color Lit = new Color(0.36f, 0.86f, 0.46f), Ink = new Color(0.01f, 0.07f, 0.03f), Said = new Color(0.66f, 0.88f, 0.70f);

    /// <summary>How far up the screen it reaches now, in pixels: what else is written down there goes over it.</summary>
    public static float Top { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => Top = 0f;

    readonly RectTransform canvas, card, strip, tick;
    readonly CanvasGroup fade, words;
    readonly Image edge, fill, track, along, glow;
    readonly Outline border;
    readonly TextMeshProUGUI chapter, count, skip, body, action, figures;

    float shown, clear = 1920f, wide = Widest, high = 190f, bodyHigh = 34f, fresh = 9f, done = -1f, part, filled, letters;
    string bodyText = "", actionText = "";
    Tone tone;
    float step;

    public RectTransform Canvas => canvas;
    /// <summary>All of what it says can be read.</summary>
    public bool Written => letters >= body.textInfo.characterCount;

    public TrainingCard(Transform parent)
    {
        canvas = FacilityUi.Canvas("TrainingCanvas", 8, parent);
        card = FacilityUi.Panel(canvas, "Training", 0, 0, wide, high, new Color(0.010f, 0.028f, 0.019f, 0.95f), true);
        card.anchorMin = card.anchorMax = card.pivot = Vector2.zero;
        border = card.GetComponent<Outline>();
        fade = card.gameObject.AddComponent<CanvasGroup>();
        glow = Bar("Glow", new Color(0.4f, 1f, 0.5f, 0f));
        edge = Bar("Edge", FacilityUi.Green);
        chapter = Line("Chapter", 24, TextAlignmentOptions.Left, FacilityUi.Dim);
        count = Line("Count", 24, TextAlignmentOptions.Right, FacilityUi.Dim);
        skip = Line("Skip", 24, TextAlignmentOptions.Right, FacilityUi.Dim);
        track = Bar("Track", new Color(FacilityUi.Border.r, FacilityUi.Border.g, FacilityUi.Border.b, 0.55f));
        along = Bar("Along", Lit);
        var held = new GameObject("Words", typeof(RectTransform)).GetComponent<RectTransform>();
        FacilityUi.Place(held, card, 0, 0, 0, 0);
        words = held.gameObject.AddComponent<CanvasGroup>();
        body = FacilityUi.Text(held, "Body", Pad, BodyAt, 100, 34, BodySize, TextAlignmentOptions.TopLeft);
        body.textWrappingMode = TextWrappingModes.Normal;
        body.color = Said;
        strip = FacilityUi.Panel(held, "Strip", Pad, 0, 100, StripHigh, FacilityUi.RowIdle, false);
        fill = FacilityUi.Panel(strip, "Fill", 0, 0, 0, StripHigh, FacilityUi.RowSelected, false).GetComponent<Image>();
        action = FacilityUi.Text(strip, "Action", 14, 0, 100, StripHigh, 32, TextAlignmentOptions.Left);
        FacilityUi.MayShrink(action, 0.62f);
        figures = FacilityUi.Text(strip, "Figures", 0, 0, 100, StripHigh, 28, TextAlignmentOptions.Right);
        // A tick, out of two strokes: the font has none.
        tick = new GameObject("Tick", typeof(RectTransform)).GetComponent<RectTransform>();
        FacilityUi.Place(tick, strip, 14, 0, 30, StripHigh);
        Stroke(tick, 7f, 27f, 12f, -45f);
        Stroke(tick, 17f, 23f, 23f, 45f);
        tick.gameObject.SetActive(false);
        fade.alpha = 0f;
        fade.blocksRaycasts = false;
    }

    static void Stroke(RectTransform on, float x, float y, float length, float turn)
    {
        var s = FacilityUi.Panel(on, "Stroke", 0, 0, length, 4.5f, Ink, false);
        s.pivot = new Vector2(0.5f, 0.5f);
        s.anchoredPosition = new Vector2(x, -y);
        s.localRotation = Quaternion.Euler(0f, 0f, turn);
    }

    Image Bar(string name, Color colour) => FacilityUi.Panel(card, name, 0, 0, 10, 3, colour, false).GetComponent<Image>();

    TextMeshProUGUI Line(string name, float size, TextAlignmentOptions align, Color colour)
    {
        var t = FacilityUi.Text(card, name, Pad, 9, 100, 28, size, align);
        t.color = colour;
        return t;
    }

    /// <summary>Another step, or what has to be put right before it can go on.</summary>
    public void Say(string where, string of, float overall, string why, Tone how)
    {
        chapter.text = where;
        count.text = of;
        step = overall;
        tone = how;
        done = -1f;
        if (bodyText != why)
        {
            bodyText = why;
            body.text = why;
            body.ForceMeshUpdate();
            letters = 0f;
            fresh = 0f;
        }
        else letters = 9999f;
    }

    /// <summary>What is to be done now, how far it has been (below zero: that can't be told), and what the instruments say.</summary>
    public void Do(string what, float far, string now, string away)
    {
        actionText = what;
        part = far;
        Set(figures, now ?? "");
        Set(skip, away ?? "");
    }

    /// <summary>That was it.</summary>
    public void Done() => done = 0f;

    public void Tick(float dt, bool wanted)
    {
        shown = Mathf.MoveTowards(shown, wanted ? 1f : 0f, dt * 3.4f);
        fade.alpha = Mathf.Clamp01(shown * 1.5f);
        float unit = canvas.lossyScale.x;
        if (shown <= 0f) { Top = 0f; return; }

        // As wide as there is room for, with the folder up as well.
        float free = Mathf.Min(canvas.rect.width, RunPapers.Free / Mathf.Max(0.01f, unit)), target = Mathf.Min(Widest, free - Margin * 2f);
        float quick = 1f - Mathf.Exp(-dt * 12f);
        wide = Mathf.Abs(wide - target) < 1f ? target : Mathf.Lerp(wide, target, quick);
        clear = Mathf.Abs(clear - free) < 1f ? free : Mathf.Lerp(clear, free, quick);
        float inside = wide - Pad * 2f;
        body.rectTransform.sizeDelta = new Vector2(target - Pad * 2f, 200f);
        bodyHigh = Mathf.Max(34f, body.GetPreferredValues(bodyText, target - Pad * 2f, 0f).y);
        high = Mathf.Lerp(high, BodyAt + bodyHigh + 10f + StripHigh + 16f, quick);
        card.sizeDelta = new Vector2(wide, high);
        float ease = 1f - Mathf.Pow(1f - shown, 3f);
        card.anchoredPosition = new Vector2((clear - wide) * 0.5f, Mathf.Lerp(-high - 20f, Margin, ease));
        Top = (card.anchoredPosition.y + high) * unit;

        // It is typed, quickly; a new one draws the eye with its border.
        fresh += dt;
        letters += dt * 110f;
        body.maxVisibleCharacters = Mathf.Min(99999, (int)letters);
        var ink = tone == Tone.Danger ? FacilityUi.Red : tone == Tone.Repair ? FacilityUi.Amber : FacilityUi.Green;
        body.color = tone == Tone.Plain ? Said : Color.Lerp(ink, FacilityUi.Green, 0.72f);
        float call = Mathf.Exp(-fresh * 2.2f);
        border.effectColor = Color.Lerp(tone == Tone.Plain ? FacilityUi.Border : new Color(ink.r * 0.62f, ink.g * 0.62f, ink.b * 0.62f), new Color(0.75f, 1f, 0.8f), call);
        words.alpha = Mathf.Clamp01(fresh * 6f);

        if (done >= 0f) done += dt;
        bool finished = done >= 0f;
        filled = finished ? 1f : Mathf.Lerp(filled, Mathf.Clamp01(part), 1f - Mathf.Exp(-dt * 10f));
        Lay(edge, 0f, 0f, 6f, high, finished ? Lit : ink);
        Lay(glow, 0f, 0f, wide, high, new Color(0.4f, 1f, 0.5f, finished ? 0.16f * Mathf.Exp(-done * 4f) : 0f));
        Lay(track, Pad, 39f, inside, 3f, track.color);
        Lay(along, Pad, 39f, Mathf.Lerp(along.rectTransform.sizeDelta.x, inside * step, quick), 3f, Lit);

        count.rectTransform.sizeDelta = chapter.rectTransform.sizeDelta = new Vector2(inside, 28f);
        skip.rectTransform.sizeDelta = new Vector2(inside - 120f, 28f);
        strip.anchoredPosition = new Vector2(Pad, -(BodyAt + bodyHigh + 10f));
        strip.sizeDelta = new Vector2(inside, StripHigh);
        fill.rectTransform.sizeDelta = new Vector2(inside * filled, StripHigh);
        var bright = tone == Tone.Danger ? new Color(0.36f, 0.05f, 0.03f, 0.95f) : tone == Tone.Repair ? new Color(0.32f, 0.19f, 0.03f, 0.95f) : new Color(0.10f, 0.33f, 0.16f, 0.95f);
        fill.color = finished ? Color.Lerp(Color.white, Lit, Mathf.Clamp01(done * 5f)) : bright;
        tick.gameObject.SetActive(finished);
        figures.enabled = !finished;
        action.color = finished ? Ink : FacilityUi.Green;
        float room = inside - 28f - (finished || figures.text.Length == 0 ? 0f : figures.preferredWidth + 26f);
        action.rectTransform.anchoredPosition = new Vector2(finished ? 54f : 14f, 0f);
        action.rectTransform.sizeDelta = new Vector2(room - (finished ? 40f : 0f), StripHigh);
        figures.rectTransform.sizeDelta = new Vector2(inside - 14f, StripHigh);
        // On the bright strip the keys are in ink as well.
        Set(action, finished ? Bare(actionText) : $"<color={FacilityUi.Hex(ink)}>></color> {actionText}{FacilityUi.Caret}");
    }

    static void Lay(Image bar, float x, float y, float w, float h, Color colour)
    {
        bar.rectTransform.anchoredPosition = new Vector2(x, -y);
        bar.rectTransform.sizeDelta = new Vector2(w, h);
        bar.color = colour;
    }

    static string Bare(string rich) => System.Text.RegularExpressions.Regex.Replace(rich, "<[^>]*>", "");

    static void Set(TMP_Text text, string value)
    {
        if (text.text != value) text.text = value;
    }

    public void Drop() => Top = 0f;
}
