using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The run in one corner of the view: what it has gathered, what comes in a second, how much power is left, what is
/// already the facility's, and under it whatever makes the rate more or less just now (RunLedger.Factors). All that
/// has to do with knowledge is here and nowhere else. What is found all at once ticks up beside the rate; an emotion
/// brought on in a new way opens the card for its pack, with its mask and how many of the pairing's are found. When
/// containment breaks, what the run had gathered turns red and goes.
/// </summary>
public class KnowledgeCard : MonoBehaviour
{
    const float Wide = 372f, Pad = 18f, Inside = Wide - Pad * 2f, Closed = 194f, Row = 27f;
    const int Most = 7;
    /// <summary>How high a pack stands on the card, for how long, and the most marks for how many are found.</summary>
    const float PackHigh = 92f, PackFor = 6f;
    const int MostMarks = 16;

    ExperimentController room;
    RunController run;
    RectTransform card, body, power;
    CanvasGroup fade;
    Image powerBar, flash;
    TextMeshProUGUI title, state, gathered, rate, below, per, powerName, powerLeft, totalName, total, found;
    readonly List<(TextMeshProUGUI name, TextMeshProUGUI by)> rows = new List<(TextMeshProUGUI, TextMeshProUGUI)>();
    float height = Closed, shownRate, refreshAt, lost, counted;
    RectTransform pack;
    CanvasGroup packFade;
    Image packBack;
    RawImage mask;
    TextMeshProUGUI packName, packWhat, packWorth;
    readonly Image[] marks = new Image[MostMarks];
    float markX;
    ScpFileTheme theme;

    /// <summary>The card itself, for whoever points at it.</summary>
    public RectTransform Card => card;

    void Start()
    {
        // Over the tutorial's panel: what was just found has to be seen while that is open too.
        Build(FacilityUi.Canvas("RunCard", 10, transform));
        room = FindFirstObjectByType<ExperimentController>();
        run = FindFirstObjectByType<RunController>();
    }

    void Build(Transform canvas)
    {
        card = FacilityUi.Panel(canvas, "Run", 24, 24, Wide, Closed, new Color(0.012f, 0.032f, 0.021f, 0.9f), true);
        fade = card.gameObject.AddComponent<CanvasGroup>();
        flash = FacilityUi.Panel(card, "Flash", 0, 0, Wide, Closed, Color.clear, false).GetComponent<Image>();
        title = Line("Title", 8, 26, 24, TextAlignmentOptions.Left, FacilityUi.Dim);
        state = Line("State", 8, 26, 24, TextAlignmentOptions.Right, FacilityUi.Dim);
        FacilityUi.Rule(card, Pad, 37, Inside);
        gathered = Line("Gathered", 40, 58, 64, TextAlignmentOptions.Left, FacilityUi.Green);
        rate = Line("Rate", 46, 52, 42, TextAlignmentOptions.Right, FacilityUi.Green);
        // The two stand side by side: a long number gives way to the rate.
        gathered.rectTransform.sizeDelta = new Vector2(Inside * 0.56f, 58f);
        FacilityUi.MayShrink(gathered, 0.5f);
        below = Line("Below", 95, 24, 22, TextAlignmentOptions.Left, FacilityUi.Dim);
        below.rectTransform.sizeDelta = new Vector2(Inside * 0.62f, 24f);
        FacilityUi.MayShrink(below, 0.6f);
        per = Line("Per", 95, 24, 22, TextAlignmentOptions.Right, FacilityUi.Dim);
        found = Line("Found", 95, 24, 24, TextAlignmentOptions.Right, FacilityUi.Amber);
        FacilityUi.Rule(card, Pad, 125, Inside);
        powerName = Line("PowerName", 131, 26, 24, TextAlignmentOptions.Left, FacilityUi.Dim);
        powerLeft = Line("PowerLeft", 131, 26, 24, TextAlignmentOptions.Right, FacilityUi.Green);
        var slot = FacilityUi.Panel(card, "PowerSlot", Pad + 104, 139, Inside - 104 - 74, 11, new Color(0.08f, 0.17f, 0.11f, 1f), false);
        power = slot;
        powerBar = FacilityUi.Panel(slot, "Power", 0, 0, slot.sizeDelta.x, 11, FacilityUi.Green, false).GetComponent<Image>();
        totalName = Line("TotalName", 159, 26, 24, TextAlignmentOptions.Left, FacilityUi.Dim);
        total = Line("Total", 159, 26, 24, TextAlignmentOptions.Right, FacilityUi.Green);
        Pack();
        body = FacilityUi.Panel(card, "Factors", 0, Closed - 4, Wide, 10, Color.clear, false);
        FacilityUi.Rule(body, Pad, 0, Inside);
        for (int i = 0; i < Most; i++)
        {
            var name = FacilityUi.Text(body, "Name", Pad, 6 + i * Row, Inside * 0.7f, Row, 24, TextAlignmentOptions.Left);
            name.color = FacilityUi.Dim;
            FacilityUi.MayShrink(name);
            rows.Add((name, FacilityUi.Text(body, "By", Pad, 6 + i * Row, Inside, Row, 24, TextAlignmentOptions.Right)));
        }
        body.gameObject.SetActive(false);
    }

    /// <summary>An emotion found for the first time: its mask, its name, what it is worth, and a mark for each of the pairing's.</summary>
    void Pack()
    {
        theme = Resources.Load<ScpFileTheme>("ScpFileTheme");
        pack = FacilityUi.Panel(card, "Pack", 10, Closed - 4f, Wide - 20f, PackHigh - 8f, new Color(0.16f, 0.105f, 0.015f, 0.96f), true);
        packFade = pack.gameObject.AddComponent<CanvasGroup>();
        packBack = pack.GetComponent<Image>();
        const float tall = PackHigh - 24f, wide = tall * 0.8f, x = wide + 22f, w = Wide - 20f - wide - 34f;
        mask = new GameObject("Mask", typeof(RectTransform)).AddComponent<RawImage>();
        FacilityUi.Place(mask.rectTransform, pack, 8, 8, wide, tall);
        mask.raycastTarget = false;
        packWhat = Say("What", 6, 22, 21, TextAlignmentOptions.Left, FacilityUi.Amber);
        packName = Say("Name", 26, 32, 32, TextAlignmentOptions.Left, FacilityUi.Green);
        packWorth = Say("Worth", 14, 44, 44, TextAlignmentOptions.Right, FacilityUi.Amber);
        packWhat.rectTransform.sizeDelta = packName.rectTransform.sizeDelta = new Vector2(w * 0.58f, 32f);
        packWhat.rectTransform.sizeDelta = new Vector2(w * 0.58f, 22f);
        packWorth.rectTransform.sizeDelta = new Vector2(w * 0.42f, 44f);
        packWorth.rectTransform.anchoredPosition += new Vector2(w * 0.58f, 0f);
        foreach (var t in new[] { packWhat, packName, packWorth }) FacilityUi.MayShrink(t, 0.5f);
        markX = x;
        for (int i = 0; i < MostMarks; i++) marks[i] = FacilityUi.Panel(pack, "Mark", x + i * 17f, PackHigh - 25f, 12, 7, FacilityUi.Amber, false).GetComponent<Image>();
        pack.gameObject.SetActive(false);

        TextMeshProUGUI Say(string name, float y, float h, float size, TextAlignmentOptions align, Color color)
        {
            var t = FacilityUi.Text(pack, name, x, y, w, h, size, align);
            t.color = color;
            return t;
        }
    }

    /// <summary>How far the card is open for the last pack: it comes in quickly, stays, and closes again.</summary>
    float PackOpen(RunLedger ledger)
    {
        float age = Time.time - ledger.PackAt;
        if (age > PackFor) { if (pack.gameObject.activeSelf) pack.gameObject.SetActive(false); return 0f; }
        var p = ledger.LastPack;
        if (!pack.gameObject.activeSelf)
        {
            pack.gameObject.SetActive(true);
            // What is counted up from.
            counted = Mathf.Max(0f, ledger.Gathered - p.Amount);
        }
        int face = (int)p.Emotion;
        mask.texture = theme != null && face < theme.emotions.Length ? theme.emotions[face] : null;
        mask.color = mask.texture == null ? Color.clear : Color.Lerp(Color.black, Color.white, Mathf.Clamp01((age - 0.15f) * 1.4f));
        Set(packWhat, Loc.T("DISCOVERED"));
        Set(packName, Loc.T(EmotionCatalog.Name(p.Emotion)));
        Set(packWorth, $"+{FacilityUi.Num(p.Amount)}");
        // Side by side, however many there are: voices have twice as many as the other desks.
        float step = Mathf.Min(17f, (Wide - 20f - markX - 14f) / Mathf.Max(1, p.Of));
        for (int i = 0; i < MostMarks; i++)
        {
            marks[i].enabled = i < p.Of;
            marks[i].rectTransform.anchoredPosition = new Vector2(markX + i * step, marks[i].rectTransform.anchoredPosition.y);
            marks[i].rectTransform.sizeDelta = new Vector2(step * 0.7f, marks[i].rectTransform.sizeDelta.y);
            // The last one fills a moment after the rest.
            float full = i < p.Number - 1 ? 1f : i == p.Number - 1 ? Mathf.Clamp01((age - 0.5f) * 2.5f) : 0f;
            marks[i].color = Color.Lerp(new Color(FacilityUi.Amber.r, FacilityUi.Amber.g, FacilityUi.Amber.b, 0.2f), FacilityUi.Amber, full);
        }
        float open = Mathf.SmoothStep(0f, 1f, Mathf.Min(age / 0.35f, (PackFor - age) / 0.5f));
        packFade.alpha = Mathf.Clamp01(open * 1.6f - 0.6f);
        packBack.color = Color.Lerp(new Color(0.42f, 0.28f, 0.05f, 0.96f), new Color(0.10f, 0.068f, 0.012f, 0.96f), Mathf.Clamp01(age * 0.8f));
        return open;
    }

    TextMeshProUGUI Line(string name, float y, float h, float size, TextAlignmentOptions align, Color color)
    {
        var t = FacilityUi.Text(card, name, Pad, y, Inside, h, size, align);
        t.color = color;
        return t;
    }

    void Update()
    {
        if (room == null) { fade.alpha = 0f; return; }
        // Not over an ending or the report, where nothing of it counts any more.
        fade.alpha = Mathf.MoveTowards(fade.alpha, room.ContainmentLost || run != null && run.Over && FacilityUi.ModalOpen ? 0f : 1f, Time.unscaledDeltaTime * 0.7f);

        var ledger = room.Ledger;
        shownRate = Mathf.Lerp(shownRate, ledger.Rate, 1f - Mathf.Exp(-Time.deltaTime * 7f));
        float goneFor = Time.time - ledger.LostAt, foundFor = Time.time - ledger.FoundAt;
        // It goes red and sinks: no strobing.
        flash.color = new Color(0.75f, 0.06f, 0.03f, goneFor < 4f ? 0.5f * Mathf.Exp(-goneFor * 0.9f) : 0f);
        found.alpha = foundFor < 2.6f ? Mathf.Clamp01((2.6f - foundFor) * 1.6f) : 0f;
        per.alpha = 1f - found.alpha;

        int count = goneFor < 4f ? 0 : Mathf.Min(Most, ledger.Factors.Count);
        float want = Closed + (count > 0 ? 8f + count * Row : 0f), extra = PackOpen(ledger) * PackHigh;
        height = Mathf.Lerp(height, want, 1f - Mathf.Exp(-Time.deltaTime * 11f));
        if (Mathf.Abs(height - want) < 0.5f) height = want;
        card.sizeDelta = new Vector2(Wide, height + extra);
        body.anchoredPosition = new Vector2(body.anchoredPosition.x, -(Closed - 4f) - extra);
        // A pack is counted in; what comes in by itself is simply there.
        counted = Time.time - ledger.PackAt < 1.6f ? Mathf.Lerp(counted, ledger.Gathered, 1f - Mathf.Exp(-Time.deltaTime * 4f)) : ledger.Gathered;
        flash.rectTransform.sizeDelta = card.sizeDelta;
        if (body.gameObject.activeSelf != count > 0) body.gameObject.SetActive(count > 0);
        for (int i = 0; i < Most; i++)
        {
            // Each comes in once the card has opened as far as it.
            rows[i].name.enabled = rows[i].by.enabled = i < count && height >= Closed + 4f + (i + 1) * Row;
        }

        if (Time.unscaledTime < refreshAt) return;
        refreshAt = Time.unscaledTime + 0.1f;
        Write(ledger, goneFor);
    }

    void Write(RunLedger ledger, float goneFor)
    {
        Set(title, Loc.T(TrainingRun.On ? "TRAINING" : "THIS RUN"));
        bool running = room.IsRunning;
        Set(state, !running ? $"<color={FacilityUi.DimHex}>{Loc.T("STANDBY")}</color>"
            : room.IsRecording ? $"<color={FacilityUi.GreenHex}>{Loc.T("RECORDING")}</color>" : $"<color={FacilityUi.AmberHex}>{Loc.T("NOT RECORDED")}</color>");
        if (goneFor < 4f)
        {
            if (goneFor < 0.2f) lost = ledger.LastLost;
            Set(gathered, $"<color={FacilityUi.RedHex}>-{FacilityUi.Num(lost)}</color>");
            Set(below, $"<color={FacilityUi.RedHex}>{Loc.T("LOST IN THE BREACH")}</color>");
        }
        else
        {
            Set(gathered, FacilityUi.Num(counted));
            // It is only the facility's once the run has ended.
            Set(below, $"<color={(ledger.Gathered >= 1f && room.Agitation > 0.8f ? FacilityUi.RedHex : FacilityUi.DimHex)}>{Loc.T("KNOWLEDGE, NOT YET FILED")}</color>");
        }
        Set(rate, $"<color={(running ? FacilityUi.GreenHex : FacilityUi.DimHex)}>+{shownRate.ToString(shownRate < 100f ? "0.0" : "0", System.Globalization.CultureInfo.InvariantCulture)}</color>");
        Set(per, Loc.T("PER SECOND"));
        Set(found, $"+{FacilityUi.Num(ledger.LastFound)}");
        for (int i = 0; i < Mathf.Min(Most, ledger.Factors.Count); i++)
        {
            var f = ledger.Factors[i];
            Set(rows[i].name, Loc.T(f.Name));
            string color = f.Unknown ? FacilityUi.AmberHex : f.By > 1.005f ? FacilityUi.GreenHex : f.By < 0.995f ? FacilityUi.RedHex : FacilityUi.DimHex;
            Set(rows[i].by, $"<color={color}>x{(f.Unknown ? "?" : f.By.ToString("0.0#", System.Globalization.CultureInfo.InvariantCulture))}</color>");
        }

        var values = GlobalValuesManager.Instance;
        float left = values != null ? values.Battery : 0f, all = values != null ? Mathf.Max(1f, values.MaxBattery) : 1f, part = Mathf.Clamp01(left / all);
        var ink = part < 0.12f ? FacilityUi.Red : part < 0.3f ? FacilityUi.Amber : FacilityUi.Green;
        Set(powerName, Loc.T("POWER"));
        // As much room as the word takes in this language.
        float from = Mathf.Max(88f, powerName.preferredWidth + 14f), wide = Inside - from - 74f;
        power.anchoredPosition = new Vector2(Pad + from, power.anchoredPosition.y);
        power.sizeDelta = new Vector2(wide, power.sizeDelta.y);
        powerBar.rectTransform.sizeDelta = new Vector2(wide * part, power.sizeDelta.y);
        powerBar.color = ink;
        Set(powerLeft, $"{Mathf.CeilToInt(left)} s");
        powerLeft.color = ink;
        Set(totalName, Loc.T("FACILITY TOTAL"));
        Set(total, FacilityUi.Num(ResearchProgress.Knowledge));
    }

    static void Set(TMP_Text text, string value)
    {
        if (text.text != value) text.text = value;
    }
}
