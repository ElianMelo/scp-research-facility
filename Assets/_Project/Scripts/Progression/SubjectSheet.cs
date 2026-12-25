using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The subject's file as it lies under the protocol's clip: what each thing that can be chosen at this desk brings out in
/// it, how that pays and which way it takes the subject, written in once it has been seen; what a first sight of the
/// others is worth (for voices, a chart: VoiceChart.cs); and this protocol's test log. The rest of the file is in its folder (ScpFileScreen).
/// </summary>
public partial class PaperSheet
{
    static readonly Color MarkerInk = new Color(1f, 0.69f, 0.12f);
    const float ColumnEmotion = 66f, ColumnPays = 298f, ColumnStirs = 392f, ColumnPack = 494f;

    /// <summary>One thing that can be chosen, and what is known of it.</summary>
    class AnswerRow
    {
        public Stimulus Choice;
        public Response Response;
        public Elicitation By;
        public string Key;
        public RawImage Marker, Mask;
        public InkArrows Pointer, Arrows;
        public TMP_Text Name, Feels, Pays, Stirs, Pack, PackNote;
        /// <summary>How far what it brings out has come out from under its bar.</summary>
        public float Open;
        public bool Known;
    }

    readonly List<AnswerRow> answers = new List<AnswerRow>();
    TMP_Text answered;
    AnswerRow opening;

    void SubjectFile()
    {
        var subject = room.Profile;
        var file = ScpFile.Of(subject.Id);
        Letterhead();

        var plate = ScpFileScreen.Box(Root, "Plate", Margin, 88, 438, 66, Plate).rectTransform;
        ScpFileScreen.Say(plate, "What", 16, 7, 406, 17, 13, new Color(Pale.r, Pale.g, Pale.b, 0.72f), TextAlignmentOptions.TopLeft, Typewriter, Loc.T("SUBJECT FILE"));
        ScpFileScreen.Say(plate, "Name", 15, 20, 408, 42, 33, Pale, TextAlignmentOptions.Left, Heavy, subject.Designation);
        ScpFileScreen.Say(Root, "Class", Margin, 160, 438, 20, 15, Ink, TextAlignmentOptions.TopLeft, Heavy, $"{subject.ObjectClass}  <color={SoftHex}>/</color>  \"{Loc.T(subject.Nickname)}\"");
        ScpFileScreen.Say(Root, "Open", Margin, 181, 438, 18, 13, InkHint, TextAlignmentOptions.TopLeft, Typewriter,
            Loc.F("{0}: {1}% of the file open.", subject.Designation, ScpArchive.Percent(subject.Id)));
        Portrait((int)subject.Id < theme.portraits.Length ? theme.portraits[(int)subject.Id] : null, subject.Id);

        var band = ScpFileScreen.Box(Root, "Band", Margin, 208, Width, 30, Plate).rectTransform;
        ScpFileScreen.Say(band, "Heading", 12, 0, Width * 0.78f, 30, 17, Pale, TextAlignmentOptions.Left, Heavy, Loc.F("WHAT IT ANSWERS TO: {0}", Loc.T(SubjectCatalog.Of(protocol).Short)));
        answered = ScpFileScreen.Type(band, "Count", 12, 0, Width - 24, 30, 16, Pale, TextAlignmentOptions.Right, Typewriter);

        var how = ScpFileScreen.Type(Root, "How", Margin, 243, Width, 56, 14.5f, Ink, TextAlignmentOptions.Left, Typewriter);
        how.textWrappingMode = TextWrappingModes.Normal;
        ScpFileScreen.Fit(how, 10f);
        how.text = $"{Loc.T(room.ToFindOut)} {Loc.T("The first time is worth a pack of knowledge, and every next pack is larger.")}";

        const float head = 304f, first = 325f, last = 764f;
        // What a voice brings out can't be listed: it has a chart (VoiceChart.cs).
        voices = room is PhoneticExperiment { Charted: true } speaks ? speaks : null;
        if (voices != null) VoiceTable();
        else
        {
            ScpFileScreen.Box(Root, "Rule", Margin, head - 1, Width, 1, InkSoft);
            Head(room.ChoiceKind, 0f, ColumnPays - 8f, TextAlignmentOptions.Left);
            Head("KNOWLEDGE", ColumnPays - 4f, ColumnStirs - ColumnPays, TextAlignmentOptions.Center);
            Head("AGITATION", ColumnStirs, ColumnPack - ColumnStirs - 4f, TextAlignmentOptions.Center);
            Head("PACK", ColumnPack, Width - ColumnPack, TextAlignmentOptions.Center);
            ScpFileScreen.Box(Root, "Rule", Margin, first - 2, Width, 2, Ink);
            var choices = room.Choices.ToList();
            float row = (last - first) / choices.Count;
            for (int i = 0; i < choices.Count; i++) answers.Add(Answer(choices[i], first + i * row, row, i));
        }

        // What the sessions of this protocol have turned up about it.
        var log = file.Section(ScpFile.Log(protocol));
        var under = ScpFileScreen.Box(Root, "Band", Margin, 774, Width, 27, Plate).rectTransform;
        ScpFileScreen.Say(under, "Heading", 12, 0, Width * 0.7f, 27, 15.5f, Pale, TextAlignmentOptions.Left, Heavy, Loc.F("TEST LOG {0}", $"{subject.Code}-{(int)protocol + 1}"));
        ScpFileScreen.Say(under, "Open", 12, 0, Width - 24, 27, 14.5f, Pale, TextAlignmentOptions.Right, Typewriter, Loc.F("{0}% OPEN", Mathf.RoundToInt(ScpArchive.LogProgress(subject.Id, protocol) * 100f)));
        var text = ScpFileScreen.Type(Root, "Log", Margin, 807, Width, 146, 18.5f, Ink, TextAlignmentOptions.TopLeft, Typewriter);
        text.textWrappingMode = TextWrappingModes.Normal;
        ScpFileScreen.Fit(text, 10f);
        var sb = new StringBuilder();
        foreach (var (plain, f) in log.Runs)
            sb.Append(f == null ? plain : !ScpArchive.Declassified(subject.Id, f) ? TextBars.Bar(f.Text, BarHex)
                : ScpArchive.Unread(subject.Id, f) ? TextBars.Marker(f.Text, MarkerHex) : f.Text);
        text.text = sb.ToString();

        ScpFileScreen.Box(Root, "Rule", Margin, 958, Width, 1, InkSoft);
        Foot(Loc.F("The whole file: [{0}], then [{1}].", "ESC", "F"));
        RepaintAnswers();

        void Head(string english, float x, float w, TextAlignmentOptions align) =>
            ScpFileScreen.Say(Root, "Head", Margin + x, head, w, 20, 12.5f, InkHint, align, Heavy, Loc.T(english));
    }

    /// <summary>Its photograph, taped over the corner of the sheet.</summary>
    void Portrait(Texture2D picture, SubjectId id)
    {
        const float w = 142f, h = 172f;
        var frame = new GameObject("Portrait", typeof(RectTransform)).GetComponent<RectTransform>();
        FacilityUi.Place(frame, Root, Margin + Width - w + 8f, 24, w, h);
        frame.localRotation = Quaternion.Euler(0f, 0f, -2.4f);
        Mount(frame, w, h, 7f);
        var print = ScpFileScreen.Picture(frame, "Print", picture, 8, 8, w - 16, h - 16, picture != null ? Color.white : Plate);
        if (picture != null)
        {
            // So small, only its head and shoulders are of use: in the upper middle for those that stand, and lower on the left for 939, on all fours.
            bool low = id == SubjectId.Scp939;
            float wide = low ? 0.6f : 0.76f, part = wide * (h - 16f) / (w - 16f) * picture.width / picture.height;
            print.uvRect = new Rect(low ? 0.17f : 0.1f, Mathf.Max(0f, (low ? 0.9f : 0.97f) - part), wide, part);
        }
        ScpFileScreen.Picture(frame, "Tape", theme.tape, w * 0.5f - 40f, -15, 80, 28, new Color(1f, 1f, 1f, 0.88f)).rectTransform.localRotation = Quaternion.Euler(0f, 0f, 3.5f);
    }

    /// <summary>The white edge of a photograph, and a little shade under it.</summary>
    void Mount(RectTransform frame, float w, float h, float shade)
    {
        for (int i = 0; i < 3; i++)
            ScpFileScreen.Box(frame, "Shade", 1.5f - i, 2.5f - i * 0.4f, w + shade * 0.25f * (i + 1), h + shade * 0.3f * (i + 1), new Color(0.06f, 0.04f, 0.02f, 0.13f));
        ScpFileScreen.Box(frame, "Mount", 0, 0, w, h, new Color(0.90f, 0.885f, 0.84f));
    }

    AnswerRow Answer(ExperimentController.DeskChoice choice, float y, float high, int i)
    {
        var a = new AnswerRow { Choice = choice.Stimulus };
        a.Response = EmotionCatalog.Answer(room.Profile, protocol, choice.Stimulus, out a.By);
        a.Key = a.By != null ? ScpArchive.Key(a.Response.Emotion, a.By) : "";
        if (i % 2 == 1) ScpFileScreen.Box(Root, "Stripe", Margin, y, Width, high, new Color(0.10f, 0.07f, 0.03f, 0.05f));
        // What is chosen now has the marker drawn over it, and a finger at the edge of the sheet.
        a.Marker = ScpFileScreen.Box(Root, "Marker", Margin - 4, y + 3, Width + 8, high - 6, Color.clear);
        a.Pointer = Arrows(Margin - 25, y + high * 0.5f - 10f, 20, 20, 90f);
        a.Pointer.color = RedInk;
        ScpFileScreen.Box(Root, "Line", Margin, y + high - 1, Width, 1, new Color(Ink.r, Ink.g, Ink.b, 0.28f));

        float tall = Mathf.Min(high - 9f, 70f), wide = tall * 0.8f, mid = y + high * 0.5f - 0.5f;
        var frame = new GameObject("Mask", typeof(RectTransform)).GetComponent<RectTransform>();
        FacilityUi.Place(frame, Root, Margin + 3, mid - tall * 0.5f, wide, tall);
        frame.localRotation = Quaternion.Euler(0f, 0f, i % 2 == 0 ? 1.2f : -1f);
        Mount(frame, wide, tall, 4f);
        ScpFileScreen.Box(frame, "Dark", 3.5f, 3.5f, wide - 7, tall - 7, Plate);
        a.Mask = ScpFileScreen.Picture(frame, "Print", null, 3.5f, 3.5f, wide - 7, tall - 7, Color.clear);

        a.Name = Word("Choice", ColumnEmotion, mid - 27, ColumnPays - ColumnEmotion - 8f, 27, 20, TextAlignmentOptions.Left, Heavy, Ink);
        a.Feels = Word("Feels", ColumnEmotion, mid + 1, ColumnPays - ColumnEmotion - 8f, 24, 17.5f, TextAlignmentOptions.Left, Typewriter, Ink);
        a.Pays = Word("Pays", ColumnPays - 4f, mid - 22, ColumnStirs - ColumnPays, 44, 30, TextAlignmentOptions.Center, Heavy, Ink);
        a.Arrows = Arrows(Margin + ColumnStirs + (ColumnPack - ColumnStirs - 4f) * 0.5f - 12f, mid - 24, 24, 27, 0f);
        a.Stirs = Word("Stirs", ColumnStirs, mid + 5, ColumnPack - ColumnStirs - 4f, 18, 13.5f, TextAlignmentOptions.Center, Heavy, Ink);
        a.Pack = Word("Pack", ColumnPack, mid - 23, Width - ColumnPack, 30, 25, TextAlignmentOptions.Center, Heavy, Ink);
        a.PackNote = Word("PackNote", ColumnPack, mid + 6, Width - ColumnPack, 17, 11.5f, TextAlignmentOptions.Center, Typewriter, InkHint);
        a.Known = Seen(a);
        a.Open = a.Known && !(read && ScpArchive.Unseen(room.Profile.Id, a.Key)) ? 1f : 0f;
        return a;

        TMP_Text Word(string name, float x, float at, float w, float h, float size, TextAlignmentOptions align, TMP_FontAsset font, Color ink)
        {
            var t = ScpFileScreen.Type(Root, name, Margin + x, at, w, h, size, ink, align, font);
            ScpFileScreen.Fit(t, size * 0.55f);
            return t;
        }
    }

    InkArrows Arrows(float x, float y, float w, float h, float turned)
    {
        var arrows = new GameObject("Arrows", typeof(RectTransform)).AddComponent<InkArrows>();
        FacilityUi.Place(arrows.rectTransform, Root, x, y, w, h);
        arrows.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        arrows.rectTransform.anchoredPosition += new Vector2(w * 0.5f, -h * 0.5f);
        arrows.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -turned);
        arrows.raycastTarget = false;
        return arrows;
    }

    bool Seen(AnswerRow a) => a.By != null && ScpArchive.Known(room.Profile.Id, a.Response.Emotion, a.By);

    /// <summary>The table as it stands: what has been seen, what is chosen now, and what is still to be had.</summary>
    void RepaintAnswers()
    {
        if (voices != null) { RepaintVoices(); return; }
        var id = room.Profile.Id;
        int known = 0, n = 0;
        string price = "+" + FacilityUi.Num(Mathf.Max(1f, Mathf.Round(room.PackWorth)));
        foreach (var choice in room.Choices)
        {
            var a = answers[n++];
            a.Known = Seen(a);
            if (a.Known) known++;
            bool confirmed = a.By != null && ScpArchive.Confirmed(id, a.Response.Emotion), open = a.Known && a.Open >= 1f;
            bool felt = choice.Now && room.Emotions != null && room.Emotions.Felt != null && room.Emotions.Felt == a.Response;

            a.Marker.color = new Color(MarkerInk.r, MarkerInk.g, MarkerInk.b, !choice.Now ? 0f : felt ? 0.42f : 0.2f);
            a.Pointer.Heads = choice.Now ? 1 : 0;
            a.Name.text = choice.Fitted || a.Known ? choice.Name : TextBars.Bar("0000000000", BarHex);

            // What it brings out: under a bar of no particular length until it has been seen.
            string emotion = a.Response != null ? Loc.T(EmotionCatalog.Name(a.Response.Emotion)) : "";
            if (!choice.Fitted && !a.Known) a.Feels.text = $"<color={RedHex}>{Loc.T("NOT FITTED YET")}</color>";
            else if (!a.Known || a.Open <= 0f) a.Feels.text = TextBars.Bar("000000000", BarHex);
            else
            {
                int letters = Mathf.Clamp(Mathf.CeilToInt(a.Open * emotion.Length), 0, emotion.Length);
                a.Feels.text = (fresh.Contains(n) ? TextBars.Marker(emotion.Substring(0, letters), MarkerHex) : emotion.Substring(0, letters)) + (letters < emotion.Length ? TextBars.Bar(emotion.Substring(letters), BarHex) : "");
            }
            int mask = a.Response != null ? (int)a.Response.Emotion : -1;
            var picture = a.Known && mask >= 0 && mask < theme.emotions.Length ? theme.emotions[mask] : null;
            a.Mask.texture = picture;
            a.Mask.color = picture == null ? Color.clear : Color.Lerp(new Color(1f, 1f, 1f, 0f), Color.white, a.Open);

            int way = open ? EmotionCatalog.Stirs(a.Response.Of(EmotionMetric.Aggression, confirmed)) : 0;
            var ink = way < 0 ? GreenInk : RedInk;
            float pays = open ? a.Response.Of(EmotionMetric.Knowledge, confirmed) : 0f;
            // Its figure is entered once the emotion is confirmed; until then only how good it looked on the counter.
            a.Pays.text = !open ? (choice.Fitted ? TextBars.Bar("00", BarHex) : "") : confirmed ? "x" + EmotionCatalog.Figure(pays) : new string('+', EmotionCatalog.Pays(pays));
            a.Arrows.Heads = way;
            a.Arrows.color = ink;
            a.Stirs.color = way == 0 ? Ink : ink;
            a.Stirs.text = !open ? "" : Loc.T(way < 0 ? "CALMS" : "STIRS");

            var pack = room.Ledger.Packs.Find(p => p.Key == a.Key);
            bool filed = a.By != null && ScpArchive.PackFiled(id, a.Key);
            a.Pack.text = pack.Key != null ? "+" + FacilityUi.Num(pack.Amount) : filed || !choice.Fitted || a.By == null ? "" : price;
            a.Pack.color = pack.Key != null ? GreenInk : RedInk;
            a.PackNote.text = pack.Key != null ? Loc.T("IN THIS RUN") : filed ? Loc.T("FILED") : choice.Fitted ? Loc.T("TO BE HAD") : "";
            a.PackNote.rectTransform.anchoredPosition = new Vector2(a.PackNote.rectTransform.anchoredPosition.x, a.Pack.rectTransform.anchoredPosition.y - (filed && pack.Key == null ? 14.5f : 29f));
        }
        answered.text = Loc.F("{0} OF {1}", known, answers.Count);
    }

    float looked;

    /// <summary>It is being read: what the chamber has just shown is written in, and the marker goes along with the desk.</summary>
    void ReadAnswers(float dt)
    {
        if (voices != null) FollowVoice();
        if (opening == null)
        {
            waiting -= dt;
            if (waiting <= 0f) opening = answers.Find(a => a.Open < 1f && Seen(a));
        }
        if (opening != null)
        {
            opening.Open = Mathf.MoveTowards(opening.Open, 1f, dt / 0.8f);
            keyIn -= dt;
            if (keyIn <= 0f) { keyIn = Random.Range(0.05f, 0.09f); UiSounds.Key(); }
            fresh.Add(answers.IndexOf(opening) + 1);
            if (opening.Open >= 1f)
            {
                var done = opening;
                opening = null;
                waiting = 0.15f;
                ScpArchive.MarkSeen(room.Profile.Id, done.Key);
            }
        }
        else if ((looked -= dt) > 0f) return;
        looked = 0.12f;
        RepaintAnswers();
    }
}
