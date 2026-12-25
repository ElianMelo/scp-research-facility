using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// What the subject answers to a voice with, drawn: the plane that every phrase and tone lies on (VoiceMap), blacked out but
/// for the fields that have been found, which are hatched in the pencil of their emotion. The tones stand round it, the
/// phrases are lettered where they begin, and a line goes from the loaded one to where the faders have drawn it: the
/// operator sees it move while they push them, and what is still black where it could go.
/// </summary>
public sealed class VoiceChart
{
    const int Size = 448;
    /// <summary>Half of what the picture shows of the plane.</summary>
    const float Half = VoiceMap.Rim + 0.05f;

    /// <summary>The pencil of each emotion, by Emotion: the light that falls on its mask.</summary>
    public static readonly Color[] Pencils =
    {
        new Color(0.88f, 0.47f, 0.02f), new Color(0.10f, 0.29f, 0.76f), new Color(0.46f, 0.15f, 0.72f),
        new Color(0.80f, 0.06f, 0.04f), new Color(0.01f, 0.53f, 0.55f), new Color(0.26f, 0.50f, 0.04f),
    };
    static readonly Color Black = new Color(0.052f, 0.048f, 0.044f), Line = new Color(0.085f, 0.075f, 0.065f);

    // Which field each point of the picture is in, how far it is from the border to the next one, and how far from its field's middle: worked out once for a subject.
    static SubjectId? mapped;
    static byte[] field;
    static float[] border, off;

    readonly List<Elicitation> fields;
    readonly Emotion[] feels;
    readonly Color32[] pixels = new Color32[Size * Size];
    readonly Texture2D picture;
    readonly float[] drawn;

    public VoiceChart(SubjectProfile subject, List<Elicitation> all)
    {
        fields = all;
        feels = all.Select(f => subject.Emotions.First(r => r.Elicitations.Contains(f)).Emotion).ToArray();
        drawn = new float[all.Count];
        for (int i = 0; i < drawn.Length; i++) drawn[i] = -1f;
        if (mapped != subject.Id) Map(subject.Id);
        picture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { name = "VoiceChart", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
    }

    public Texture Picture => picture;
    public void Discard() => Object.Destroy(picture);

    /// <summary>Where a point of the plane is on a picture so many units wide: from its middle, up and to the right.</summary>
    public static Vector2 On(Vector2 at, float wide) => at * (wide * 0.5f / Half);

    static Vector2 PointOf(int x, int y) => new Vector2((x + 0.5f) / Size * 2f - 1f, (y + 0.5f) / Size * 2f - 1f) * Half;

    void Map(SubjectId id)
    {
        field = new byte[Size * Size];
        border = new float[Size * Size];
        off = new float[Size * Size];
        var at = fields.Select(f => f.At.Value).ToArray();
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                var p = PointOf(x, y);
                int near = 0;
                float least = float.MaxValue, edge = float.MaxValue;
                for (int i = 0; i < at.Length; i++)
                {
                    float d = (at[i] - p).sqrMagnitude;
                    if (d < least) { least = d; near = i; }
                }
                for (int i = 0; i < at.Length; i++)
                    if (i != near) edge = Mathf.Min(edge, ((at[i] - p).sqrMagnitude - least) / (2f * (at[i] - at[near]).magnitude));
                int n = y * Size + x;
                field[n] = (byte)near;
                border[n] = edge;
                off[n] = Mathf.Sqrt(least);
            }
        mapped = id;
    }

    /// <summary>Draws it with each field open so far (0 to 1); the ones that haven't changed are left as they are.</summary>
    public void Draw(System.Func<int, float> open)
    {
        var now = new float[fields.Count];
        bool any = false;
        for (int i = 0; i < now.Length; i++) { now[i] = open(i); any |= !Mathf.Approximately(now[i], drawn[i]); }
        if (!any) return;
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int n = y * Size + x, f = field[n];
                if (Mathf.Approximately(now[f], drawn[f])) continue;
                pixels[n] = At(PointOf(x, y), f, border[n], off[n], now[f]);
            }
        now.CopyTo(drawn, 0);
        picture.SetPixels32(pixels);
        picture.Apply(false);
    }

    const float Pixel = Half * 2f / Size;

    Color At(Vector2 p, int f, float edge, float from, float open)
    {
        float r = p.magnitude, inside = Mathf.Clamp01((VoiceMap.Rim - r) / Pixel + 0.5f);
        if (inside <= 0f) return Color.clear;
        // The black goes from the field's middle outwards, with a ragged edge.
        float ragged = Mathf.PerlinNoise(p.x * 9f + 40f, p.y * 9f + 40f) * 0.14f;
        float bare = open <= 0f ? 0f : open >= 1f ? 1f : Mathf.Clamp01((open * 1.15f - from - ragged) / (Pixel * 2f));

        // Printed on the sheet: rings and spokes, pale where it is blacked out.
        float a = Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg, spoke = float.MaxValue;
        for (int t = 1; t < VoiceMap.Tones; t++)
        {
            var way = VoiceMap.Way(t);
            if (Vector2.Dot(way, p) > 0f) spoke = Mathf.Min(spoke, Mathf.Abs(way.x * p.y - way.y * p.x));
        }
        float ring = Mathf.Min(Mathf.Abs(r - VoiceMap.Reach * 0.5f), Mathf.Abs(r - VoiceMap.Reach));
        bool dashed = Mathf.Repeat(a, 6f) < 3f;
        float grid = Mathf.Max(Mathf.Clamp01(1.1f - spoke / Pixel), dashed ? Mathf.Clamp01(1.1f - ring / Pixel) : 0f);
        float rim = Mathf.Clamp01(1.6f - (VoiceMap.Rim - r) / Pixel * 0.7f);

        var shut = Color.Lerp(Black * (0.86f + 0.28f * Mathf.PerlinNoise(p.x * 46f, p.y * 46f + 9f)), new Color(0.62f, 0.58f, 0.5f), grid * 0.15f);
        shut.a = 1f;

        // Pencil: strokes one way in each field, pressed harder here and there, over a thin wash of the same.
        float turn = (24f + f * 47f) * Mathf.Deg2Rad;
        float along = p.x * Mathf.Cos(turn) + p.y * Mathf.Sin(turn), across = -p.x * Mathf.Sin(turn) + p.y * Mathf.Cos(turn);
        float wander = (Mathf.PerlinNoise(along * 2.2f + f * 7f, across * 5f) - 0.5f) * 0.07f;
        float stroke = Mathf.Pow(0.5f + 0.5f * Mathf.Cos((across + wander) / 0.036f * 2f * Mathf.PI), 1.3f);
        float pressed = 0.62f + 0.6f * Mathf.PerlinNoise(along * 3.5f + 3f, across * 26f + f * 5f), grain = 0.72f + 0.5f * Mathf.PerlinNoise(p.x * 95f, p.y * 95f);
        var ink = Pencils[(int)feels[f]];
        ink.a = Mathf.Clamp01(0.46f + 0.62f * stroke * pressed * grain);
        float lines = Mathf.Max(grid * 0.45f, Mathf.Clamp01(1.5f - edge / Pixel) * 0.9f);
        ink = Color.Lerp(ink, new Color(Line.r, Line.g, Line.b, 1f), lines);

        var c = Color.Lerp(shut, ink, bare);
        c = Color.Lerp(c, new Color(Line.r, Line.g, Line.b, 1f), rim);
        c.a *= inside;
        return c;
    }
}

/// <summary>The operator's voice on the chart: a line from where the phrase begins to where the tones have drawn it, with a cross at its end; and round what is still heard a ring, which runs down.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public class VoiceNeedle : MaskableGraphic
{
    Vector2 from, to, heard;
    float left;
    static readonly Color32 Red = new Color(0.86f, 0.10f, 0.06f), Pale = new Color(0.97f, 0.93f, 0.84f), Amber = new Color(1f, 0.69f, 0.12f);

    /// <summary>All in the graphic's own units from its middle; heard only while some of it is left.</summary>
    public void Set(Vector2 begins, Vector2 ends, Vector2 lastHeard, float stillLeft)
    {
        if ((begins - from).sqrMagnitude + (ends - to).sqrMagnitude < 0.01f && Mathf.Abs(stillLeft - left) < 0.004f) return;
        from = begins; to = ends; heard = lastHeard; left = stillLeft;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        float feather = SoftImage.Feather(canvas);
        if (left > 0f) { Arc(heard, 17f, 6.5f, 1f, new Color32(12, 11, 10, 150)); Arc(heard, 17f, 4f, left, Amber); }
        foreach (var (wide, ink) in new[] { (7f, Pale), (3.2f, Red) })
        {
            float more = wide > 5f ? 2f : 0f;
            if ((to - from).sqrMagnitude > 4f) Stroke(from, to, wide, ink);
            foreach (var way in new[] { new Vector2(1f, 0f), new Vector2(0f, 1f) }) Stroke(to - way * (10f + more), to + way * (10f + more), wide, ink);
        }

        void Stroke(Vector2 a, Vector2 b, float wide, Color32 ink)
        {
            var d = (b - a).normalized;
            var n = new Vector2(-d.y, d.x);
            var clear = ink;
            clear.a = 0;
            int v = vh.currentVertCount;
            foreach (var p in new[] { a, b })
            {
                vh.AddVert(p - n * (wide * 0.5f + feather), clear, Vector2.zero);
                vh.AddVert(p - n * (wide * 0.5f), ink, Vector2.zero);
                vh.AddVert(p + n * (wide * 0.5f), ink, Vector2.zero);
                vh.AddVert(p + n * (wide * 0.5f + feather), clear, Vector2.zero);
            }
            for (int k = 0; k < 3; k++) { vh.AddTriangle(v + k, v + k + 1, v + k + 5); vh.AddTriangle(v + k, v + k + 5, v + k + 4); }
        }

        void Arc(Vector2 middle, float radius, float wide, float part, Color32 ink)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt(40 * part));
            var clear = ink;
            clear.a = 0;
            int v = vh.currentVertCount;
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.PI * (0.5f - 2f * part * i / n);
                var way = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                vh.AddVert(middle + way * (radius - wide * 0.5f - feather), clear, Vector2.zero);
                vh.AddVert(middle + way * (radius - wide * 0.5f), ink, Vector2.zero);
                vh.AddVert(middle + way * (radius + wide * 0.5f), ink, Vector2.zero);
                vh.AddVert(middle + way * (radius + wide * 0.5f + feather), clear, Vector2.zero);
            }
            for (int i = 0; i < n; i++)
                for (int k = 0; k < 3; k++)
                {
                    int q = v + i * 4 + k;
                    vh.AddTriangle(q, q + 1, q + 5);
                    vh.AddTriangle(q, q + 5, q + 4);
                }
        }
    }
}

/// <summary>The subject's sheet at the phonetic desk: in place of a row for each choice, the chart of its voices and a key to it.</summary>
public partial class PaperSheet
{
    const float ChartX = Margin - 4f, ChartY = 306f, ChartWide = 384f, KeyX = Margin + ChartWide + 8f, KeyWide = Width - ChartWide - 8f;

    PhoneticExperiment voices;
    VoiceChart chart;
    VoiceNeedle needle;
    AnswerRow silent;
    RawImage silentPatch, silentRing;
    TMP_Text nowSaid, nowFeels, nowPack, nowNote;
    InkArrows nowArrows;
    readonly List<(Emotion emotion, RawImage chip, RawImage mask, TMP_Text name, TMP_Text pays, InkArrows arrows)> key = new List<(Emotion, RawImage, RawImage, TMP_Text, TMP_Text, InkArrows)>();
    readonly List<(RawImage dot, TMP_Text letter, TMP_Text line, RawImage marker)> phraseMarks = new List<(RawImage, TMP_Text, TMP_Text, RawImage)>();
    readonly List<TMP_Text> fieldNames = new List<TMP_Text>();
    readonly List<RawImage> fieldScraps = new List<RawImage>();
    readonly List<Rect> tagged = new List<Rect>();

    void VoiceTable()
    {
        var subject = room.Profile;
        var fields = VoiceMap.Fields(subject);
        foreach (var f in fields) answers.Add(Known(f, subject.Emotions.First(r => r.Elicitations.Contains(f))));
        var quiet = EmotionCatalog.Answer(subject, protocol, Stimulus.Silence, out var bySilence);
        answers.Add(silent = Known(bySilence, quiet));

        chart = new VoiceChart(subject, fields);
        var disc = ScpFileScreen.Picture(Root, "Chart", chart.Picture, ChartX, ChartY, ChartWide, ChartWide, Color.white);
        disc.gameObject.AddComponent<Discarded>().What = chart;
        var middle = disc.rectTransform;

        // The names of what has been found, in their fields; a phrase's own field has the phrase in the middle of it.
        foreach (var f in fields)
        {
            var at = VoiceChart.On(f.At.Value, ChartWide);
            // On a scrap of the sheet's own paper, or the pencil runs through the letters.
            var under = ScpFileScreen.Box(middle, "Scrap", 0, 0, 10, 15, Color.clear);
            var name = Centred("Field", at + new Vector2(0f, f.Tone == VoiceMap.Neutral ? -18f : 0f), 78f, 17f, 13f, Ink, Heavy);
            fieldScraps.Add(under);
            fieldNames.Add(name);
        }
        for (int i = 0; i < VoiceMap.Phrases; i++)
        {
            var at = VoiceChart.On(VoiceMap.Phrase(i), ChartWide);
            var dot = ScpFileScreen.Box(middle, "Dot", ChartWide * 0.5f + at.x - 8.5f, ChartWide * 0.5f - at.y - 8.5f, 17, 17, Pale);
            phraseMarks.Add((dot, Centred("Letter", at, 17f, 17f, 13.5f, Ink, Heavy), null, null));
        }
        // The tones stand on the rim, each where it draws a voice to.
        for (int i = 1; i < VoiceMap.Tones; i++)
        {
            var label = Centred("Tone", Vector2.zero, 120f, 19f, 13f, Pale, Heavy);
            label.text = Loc.T(VoiceMap.ToneNames[i]);
            float wide = Mathf.Min(104f, label.GetPreferredValues(label.text, Mathf.Infinity, Mathf.Infinity).x + 14f);
            var at = VoiceChart.On(VoiceMap.Way(i) * VoiceMap.Rim, ChartWide);
            float most = ChartWide * 0.5f + 4f - wide * 0.5f;
            at.x = Mathf.Clamp(at.x, -most, most);
            at.y = Mathf.Clamp(at.y, -ChartWide * 0.5f + 10f, ChartWide * 0.5f - 10f);
            var back = ScpFileScreen.Box(middle, "Tag", ChartWide * 0.5f + at.x - wide * 0.5f, ChartWide * 0.5f - at.y - 10f, wide, 20, Plate);
            back.transform.SetSiblingIndex(label.transform.GetSiblingIndex());
            Put(label, at, wide - 6f, 19f);
            label.transform.SetAsLastSibling();
            tagged.Add(new Rect(at.x - wide * 0.5f, at.y - 10f, wide, 20f));
        }
        needle = new GameObject("Needle", typeof(RectTransform)).AddComponent<VoiceNeedle>();
        FacilityUi.Place(needle.rectTransform, middle, 0, 0, ChartWide, ChartWide);
        needle.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        needle.rectTransform.anchoredPosition = new Vector2(ChartWide * 0.5f, -ChartWide * 0.5f);
        needle.raycastTarget = false;

        // Silence isn't on the plane: a patch of its own in the corner beside it.
        silentRing = ScpFileScreen.Box(Root, "Ring", ChartX - 1, ChartY + ChartWide - 45, 42, 27, Color.clear);
        ScpFileScreen.Box(Root, "Edge", ChartX + 2, ChartY + ChartWide - 42, 36, 21, Ink);
        silentPatch = ScpFileScreen.Box(Root, "Silence", ChartX + 3, ChartY + ChartWide - 41, 34, 19, Plate);
        ScpFileScreen.Say(Root, "Name", ChartX + 2, ChartY + ChartWide - 19, 92, 17, 12.5f, Ink, TextAlignmentOptions.Left, Heavy, Loc.T("SILENCE"));

        // The key: what each pencil stands for, what that pays, and which way it takes the subject.
        const float high = 42f;
        for (int i = 0; i < EmotionCatalog.Count; i++)
        {
            float y = ChartY + 2f + i * high;
            var chip = ScpFileScreen.Box(Root, "Chip", KeyX, y + 1, 7, high - 5, Plate);
            ScpFileScreen.Box(Root, "Dark", KeyX + 11, y + 1, 29, high - 5, Plate);
            var mask = ScpFileScreen.Picture(Root, "Mask", null, KeyX + 11, y + 1, 29, high - 5, Color.clear);
            var name = ScpFileScreen.Type(Root, "Name", KeyX + 46, y, KeyWide - 46, 19, 15f, Ink, TextAlignmentOptions.Left, Heavy);
            ScpFileScreen.Fit(name, 9f);
            var pays = ScpFileScreen.Type(Root, "Pays", KeyX + 68, y + 18, KeyWide - 68, 19, 14f, Ink, TextAlignmentOptions.Left, Typewriter);
            ScpFileScreen.Fit(pays, 8f);
            key.Add(((Emotion)i, chip, mask, name, pays, Arrows(KeyX + 47, y + 19, 15, 17, 0f)));
        }
        float list = ChartY + 6f + EmotionCatalog.Count * high;
        ScpFileScreen.Box(Root, "Rule", KeyX, list, KeyWide, 1, InkSoft);
        for (int i = 0; i < VoiceMap.Phrases; i++)
        {
            float y = list + 5f + i * 23.5f;
            var marker = ScpFileScreen.Box(Root, "Marker", KeyX - 3, y, KeyWide + 6, 21, Color.clear);
            var line = ScpFileScreen.Type(Root, "Phrase", KeyX, y, KeyWide, 21, 13.5f, Ink, TextAlignmentOptions.Left, Typewriter);
            ScpFileScreen.Fit(line, 8f);
            phraseMarks[i] = (phraseMarks[i].dot, phraseMarks[i].letter, line, marker);
        }

        // Where the voice is that the desk is set to, and what is known of that.
        const float foot = ChartY + ChartWide + 8f;
        ScpFileScreen.Box(Root, "Rule", Margin, foot, Width, 2, Ink);
        nowSaid = ScpFileScreen.Type(Root, "Said", Margin, foot + 6, 440, 27, 20, Ink, TextAlignmentOptions.Left, Heavy);
        ScpFileScreen.Fit(nowSaid, 10f);
        nowFeels = ScpFileScreen.Type(Root, "Feels", Margin + 28, foot + 35, 410, 24, 17.5f, Ink, TextAlignmentOptions.Left, Typewriter);
        nowArrows = Arrows(Margin + 1, foot + 35, 20, 23, 0f);
        nowPack = ScpFileScreen.Type(Root, "Pack", Margin + 450, foot + 4, Width - 450, 34, 27, RedInk, TextAlignmentOptions.Center, Heavy);
        ScpFileScreen.Fit(nowPack, 14f);
        nowNote = ScpFileScreen.Type(Root, "PackNote", Margin + 450, foot + 37, Width - 450, 20, 13f, InkHint, TextAlignmentOptions.Center, Typewriter);
        ScpFileScreen.Fit(nowNote, 8f);

        TMP_Text Centred(string what, Vector2 at, float w, float h, float size, Color ink, TMP_FontAsset font)
        {
            var t = ScpFileScreen.Type(middle, what, 0, 0, w, h, size, ink, TextAlignmentOptions.Center, font);
            Put(t, at, w, h);
            ScpFileScreen.Fit(t, size * 0.6f);
            return t;
        }

        void Put(TMP_Text t, Vector2 at, float w, float h)
        {
            t.rectTransform.sizeDelta = new Vector2(w, h);
            t.rectTransform.anchoredPosition = new Vector2(ChartWide * 0.5f + at.x - w * 0.5f, -(ChartWide * 0.5f - at.y - h * 0.5f));
        }

        AnswerRow Known(Elicitation by, Response response)
        {
            var a = new AnswerRow { By = by, Response = response, Choice = by.Stimulus, Key = ScpArchive.Key(response.Emotion, by) };
            a.Known = Seen(a);
            a.Open = a.Known && !(read && ScpArchive.Unseen(subject.Id, a.Key)) ? 1f : 0f;
            return a;
        }
    }

    /// <summary>Lets go of the chart's picture along with the sheet it is on.</summary>
    class Discarded : MonoBehaviour
    {
        public VoiceChart What;
        void OnDestroy() => What?.Discard();
    }

    void RepaintVoices()
    {
        var id = room.Profile.Id;
        foreach (var a in answers) a.Known = Seen(a);
        chart.Draw(i => answers[i].Open);
        for (int i = 0; i < fieldNames.Count; i++)
        {
            var a = answers[i];
            string name = a.Open >= 1f ? Name(a) : "";
            var place = fieldNames[i].rectTransform;
            float wide = 0f;
            if (name != "")
            {
                fieldNames[i].enableAutoSizing = false;
                fieldNames[i].fontSize = 13f;
                wide = fieldNames[i].GetPreferredValues(name, Mathf.Infinity, Mathf.Infinity).x;
                if (wide > place.sizeDelta.x) { fieldNames[i].fontSize *= place.sizeDelta.x / wide; wide = place.sizeDelta.x; }
                wide += 8f;
                Aside(place, a.By, wide);
            }
            fieldNames[i].text = name;
            fieldScraps[i].rectTransform.sizeDelta = new Vector2(wide, 15f);
            fieldScraps[i].rectTransform.anchoredPosition = place.anchoredPosition + new Vector2((place.sizeDelta.x - wide) * 0.5f, -1f);
            fieldScraps[i].color = name == "" ? Color.clear : fresh.Contains(i + 1) ? new Color(1f, 0.85f, 0.5f) : new Color(0.93f, 0.89f, 0.79f, 0.94f);
        }
        silentPatch.color = silent.Open <= 0f ? Plate : Color.Lerp(Plate, Color.Lerp(VoiceChart.Pencils[(int)silent.Response.Emotion], Pale, 0.18f), silent.Open);
        silentRing.color = voices.Quiet ? MarkerInk : Color.clear;

        foreach (var (emotion, chip, mask, name, pays, arrows) in key)
        {
            var from = answers.Find(a => a.Open >= 1f && a.Response.Emotion == emotion);
            bool open = from != null, confirmed = open && ScpArchive.Confirmed(id, emotion);
            chip.color = open ? VoiceChart.Pencils[(int)emotion] : Plate;
            mask.texture = open && (int)emotion < theme.emotions.Length ? theme.emotions[(int)emotion] : null;
            mask.color = mask.texture != null ? Color.white : Color.clear;
            name.text = open ? Loc.T(EmotionCatalog.Name(emotion)) : TextBars.Bar("0000000000", BarHex);
            arrows.Heads = open ? EmotionCatalog.Stirs(from.Response.Of(EmotionMetric.Aggression, confirmed)) : 0;
            arrows.color = arrows.Heads < 0 ? GreenInk : RedInk;
            float gain = open ? from.Response.Of(EmotionMetric.Knowledge, confirmed) : 0f;
            pays.text = !open ? "" : $"{Loc.T(arrows.Heads < 0 ? "CALMS" : "STIRS")}  {(confirmed ? "x" + EmotionCatalog.Figure(gain) : new string('+', EmotionCatalog.Pays(gain)))}";
            pays.color = arrows.color;
        }

        int n = 0;
        foreach (var choice in room.Choices)
        {
            if (n >= phraseMarks.Count) break;
            var (dot, letter, line, marker) = phraseMarks[n];
            bool loaded = n == voices.Phrase;
            string sign = ((char)('A' + n)).ToString();
            dot.color = !choice.Fitted ? new Color(0.4f, 0.37f, 0.33f) : loaded ? MarkerInk : Pale;
            letter.text = sign;
            line.text = $"{sign}  {(choice.Fitted ? choice.Name : TextBars.Bar("00000000000", BarHex))}";
            marker.color = loaded ? new Color(MarkerInk.r, MarkerInk.g, MarkerInk.b, 0.42f) : Color.clear;
            n++;
        }

        // What the desk would say now, or the silence that is being kept.
        var shares = voices.Voice;
        var here = voices.Quiet ? silent : answers[Mathf.Max(0, answers.FindIndex(a => a.By == VoiceMap.Field(answers.Take(answers.Count - 1).Select(x => x.By).ToList(), VoiceMap.At(voices.Phrase, shares))))];
        nowSaid.text = voices.Quiet ? Loc.T("SILENCE") : VoiceMap.Written(VoiceMap.Note(voices.Phrase, shares));
        bool seen = here.Open >= 1f, sure = seen && ScpArchive.Confirmed(id, here.Response.Emotion);
        float worth = seen ? here.Response.Of(EmotionMetric.Knowledge, sure) : 0f;
        nowArrows.Heads = seen ? EmotionCatalog.Stirs(here.Response.Of(EmotionMetric.Aggression, sure)) : 0;
        nowArrows.color = nowArrows.Heads < 0 ? GreenInk : RedInk;
        nowFeels.text = !seen ? TextBars.Bar("0000000000000", BarHex)
            : $"{Name(here)}  <color=#{ColorUtility.ToHtmlStringRGB(nowArrows.color)}>{Loc.T(nowArrows.Heads < 0 ? "CALMS" : "STIRS")}  {(sure ? "x" + EmotionCatalog.Figure(worth) : new string('+', EmotionCatalog.Pays(worth)))}</color>";
        var pack = room.Ledger.Packs.Find(p => p.Key == here.Key);
        bool filed = ScpArchive.PackFiled(id, here.Key);
        nowPack.text = pack.Key != null ? "+" + FacilityUi.Num(pack.Amount) : filed ? "" : "+" + FacilityUi.Num(Mathf.Max(1f, Mathf.Round(room.PackWorth * here.By.Worth)));
        nowPack.color = pack.Key != null ? GreenInk : RedInk;
        nowNote.text = Loc.T(pack.Key != null ? "IN THIS RUN" : filed ? "FILED" : "TO BE HAD");
        answered.text = Loc.F("{0} OF {1}", answers.Count(a => a.Known), answers.Count);

        static string Name(AnswerRow a) => Loc.T(EmotionCatalog.Name(a.Response.Emotion));
    }

    /// <summary>The name of a field stands in the middle of it, or as near to that as it is clear of the tones' tags and still in the field.</summary>
    void Aside(RectTransform name, Elicitation field, float wide)
    {
        var all = answers.Take(answers.Count - 1).Select(x => x.By).ToList();
        var home = VoiceChart.On(field.At.Value, ChartWide) + new Vector2(0f, field.Tone == VoiceMap.Neutral ? -18f : 0f);
        foreach (var by in Steps)
        {
            var at = home + by;
            var box = new Rect(at.x - wide * 0.5f, at.y - 8f, wide, 16f);
            if (tagged.Exists(t => t.Overlaps(box)) || by != Vector2.zero && VoiceMap.Field(all, at * (VoiceMap.Rim / VoiceChart.On(Vector2.right * VoiceMap.Rim, ChartWide).x)) != field) continue;
            home = at;
            break;
        }
        name.anchoredPosition = new Vector2(ChartWide * 0.5f + home.x - name.sizeDelta.x * 0.5f, -(ChartWide * 0.5f - home.y - name.sizeDelta.y * 0.5f));
    }
    static readonly Vector2[] Steps = { new(0f, 0f), new(0f, 19f), new(0f, -19f), new(16f, 19f), new(-16f, 19f), new(16f, -19f), new(-16f, -19f), new(26f, 0f), new(-26f, 0f), new(0f, 30f), new(0f, -30f) };

    /// <summary>The needle goes along with the hand on the faders, frame by frame.</summary>
    void FollowVoice()
    {
        var shares = voices.Voice;
        needle.Set(VoiceChart.On(VoiceMap.Phrase(voices.Phrase), ChartWide), VoiceChart.On(VoiceMap.At(voices.Phrase, shares), ChartWide), VoiceChart.On(voices.HeardAt, ChartWide), voices.StillHears);
    }
}
