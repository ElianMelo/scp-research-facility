using System;
using System.Collections;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The case board, where an experiment is put together: photographs of the subjects on the left, the protocols' cards
/// on the right, red wool from the one that is picked to the other, and between them a still of that pairing with its
/// case sheet. Under them are the record of every pairing and the work order that begins the run; notes lead to
/// the training, the upgrades and the files. Thin wool joins every pairing that has a session on file.
/// What isn't cleared hangs there too, but barred. Anything can be picked with the mouse, or with the arrows and Enter;
/// 1 to 4 pick a protocol, Q and E go through the subjects.
/// Placed by Tools → Experiments → Build Main Menu (MenuRoomBuilder).
/// </summary>
public class CaseBoard : MonoBehaviour
{
    const string Red = "#8E1512", Soft = "#544A3C", Blue = "#223B66";

    [SerializeField] BoardItem[] items;
    [Tooltip("The still of the pairing, its pin, and what is typed under it.")]
    [SerializeField] Renderer still;
    [SerializeField] Transform stillPin;
    [SerializeField] TMP_Text sheetTitle, sheet, record;
    [SerializeField] GameObject restricted;
    [Tooltip("The mark that comes down on the work order.")]
    [SerializeField] Renderer stamp;
    [Tooltip("One pin for each protocol over the still: the thin wool goes round them, clear of the sheets.")]
    [SerializeField] Transform[] hubs;
    [SerializeField] Material wool, thinWool;
    [SerializeField] Texture[] portraits, stills;

    /// <summary>The protocol picked last, kept while the game runs (the subject is in Loadout).</summary>
    static int lastProtocol = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => lastProtocol = -1;

    int subject, protocol;
    BoardItem focus;
    BoardString chosen;
    readonly BoardString[] onFile = new BoardString[SubjectCatalog.SubjectCount * SubjectCatalog.ProtocolCount];
    MaterialPropertyBlock block;
    Vector2 lastPointer;
    string notice;
    float noticeUntil, stamped = -1f;
    Vector3 stampSize;

    public SubjectId Subject => (SubjectId)subject;
    public Protocol Protocol => (Protocol)protocol;
    /// <summary>What the player is told at the moment, for the line at the bottom of the screen.</summary>
    public string Line { get; private set; } = "";

    public event Action Training, Upgrades, Files, Back;
    public event Action<SubjectId, Protocol> Begin;

    public void Configure(BoardItem[] pinned, Renderer picture, Transform picturePin, TMP_Text title, TMP_Text typed, TMP_Text table, GameObject barred, Renderer mark, Transform[] over,
        Material thick, Material thin, Texture[] subjects, Texture[] pairings)
    {
        items = pinned; still = picture; stillPin = picturePin; sheetTitle = title; sheet = typed; record = table; restricted = barred; stamp = mark; hubs = over;
        wool = thick; thinWool = thin; portraits = subjects; stills = pairings;
    }

    void Awake()
    {
        block = new MaterialPropertyBlock();
        stampSize = stamp.transform.localScale;
        stamp.enabled = false;
        chosen = BoardString.Make(transform, "Wool", wool, 0.0024f, 0.02f);
        for (int i = 0; i < onFile.Length; i++) onFile[i] = BoardString.Make(transform, "Wool_" + i, thinWool, 0.0011f, 0.03f + 0.012f * (i % 4));
        subject = Loadout.Chosen.HasValue ? (int)Loadout.Chosen.Value : 0;
        if (!SubjectCatalog.Cleared((SubjectId)subject)) subject = 0;
        protocol = lastProtocol >= 0 && SubjectCatalog.Cleared((Protocol)lastProtocol) ? lastProtocol : (int)SubjectCatalog.Of((SubjectId)subject).Partner;
        if (!SubjectCatalog.Cleared((Protocol)protocol)) protocol = 0;
        Loc.Changed += Repaint;
    }

    void OnDestroy() => Loc.Changed -= Repaint;

    void Start()
    {
        Focus(items.First(i => i.What == BoardItem.Kind.Order), false);
        Repaint();
    }

    // ---------------------------------------------------------------- working it

    /// <summary>Every frame while the eyes are at the board.</summary>
    public void Work(Camera eye)
    {
        var mouse = Mouse.current;
        var keyboard = Keyboard.current;
        if (mouse != null)
        {
            var at = mouse.position.ReadValue();
            if (!FacilityUi.PointerCaptured(at))
            {
                var over = Physics.Raycast(eye.ScreenPointToRay(at), out var hit, 10f) ? hit.collider.GetComponentInParent<BoardItem>() : null;
                if (at != lastPointer && over != null) Focus(over, true);
                if (mouse.leftButton.wasPressedThisFrame && over != null) { Focus(over, true); Pick(over); return; }
            }
            lastPointer = at;
        }
        if (keyboard != null && !FacilityUi.ModalOpen)
        {
            if (keyboard.escapeKey.wasPressedThisFrame) { Back?.Invoke(); return; }
            if (keyboard.rKey.wasPressedThisFrame || keyboard.gKey.wasPressedThisFrame) { Upgrades?.Invoke(); return; }
            if (keyboard.fKey.wasPressedThisFrame) { Files?.Invoke(); return; }
            if (keyboard.tKey.wasPressedThisFrame) { Training?.Invoke(); return; }
            if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame) Step(Vector2.left);
            if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame) Step(Vector2.right);
            if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame) Step(Vector2.up);
            if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame) Step(Vector2.down);
            if (keyboard.qKey.wasPressedThisFrame) Next(-1);
            if (keyboard.eKey.wasPressedThisFrame) Next(1);
            var digits = new[] { keyboard.digit1Key, keyboard.digit2Key, keyboard.digit3Key, keyboard.digit4Key };
            for (int i = 0; i < digits.Length; i++) if (digits[i].wasPressedThisFrame) PickByKey(Item(BoardItem.Kind.Protocol, i));
            if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame)
            {
                if (IsChosen(focus)) ToOrder(); else Pick(focus);
                return;
            }
        }
        Line = Time.unscaledTime < noticeUntil ? notice : Prompt();
    }

    /// <summary>The eyes have gone elsewhere: nothing on it is under the pointer.</summary>
    public void Leave()
    {
        foreach (var i in items) i.Hover(false);
        Line = "";
    }

    public void Enter()
    {
        if (focus != null) focus.Hover(true);
        Repaint();
    }

    BoardItem Item(BoardItem.Kind kind, int index) => items.First(i => i.What == kind && i.Index == index);

    void Focus(BoardItem item, bool heard)
    {
        if (item == focus) return;
        if (focus != null) focus.Hover(false);
        focus = item;
        if (heard) { focus.Hover(true); UiSounds.Tick(); }
        Repaint();
    }

    /// <summary>To the nearest thing on that side.</summary>
    void Step(Vector2 way)
    {
        BoardItem best = null;
        float least = float.MaxValue;
        foreach (var i in items)
        {
            if (i == focus) continue;
            var d = (Vector2)(transform.InverseTransformPoint(Middle(i)) - transform.InverseTransformPoint(Middle(focus)));
            float along = Vector2.Dot(d, way), across = Mathf.Abs(d.x * way.y - d.y * way.x);
            if (along < 0.05f) continue;
            float far = along + across * 2.2f;
            if (far < least) { least = far; best = i; }
        }
        if (best != null) Focus(best, true);
    }

    static Vector3 Middle(BoardItem item) => item.GetComponentInChildren<Collider>().bounds.center;

    void Next(int by)
    {
        for (int k = 1; k <= SubjectCatalog.SubjectCount; k++)
        {
            int s = ((subject + by * k) % SubjectCatalog.SubjectCount + SubjectCatalog.SubjectCount) % SubjectCatalog.SubjectCount;
            if (!SubjectCatalog.Cleared((SubjectId)s)) continue;
            PickByKey(Item(BoardItem.Kind.Subject, s));
            return;
        }
    }

    bool IsChosen(BoardItem item) => item != null && (item.What == BoardItem.Kind.Subject && item.Index == subject || item.What == BoardItem.Kind.Protocol && item.Index == protocol);

    void ToOrder() => Focus(Item(BoardItem.Kind.Order, 0), true);

    /// <summary>A key that picks goes on to the work order, so that Enter begins what was picked.</summary>
    void PickByKey(BoardItem item)
    {
        Focus(item, true);
        if (!IsChosen(item)) Pick(item);
        if (IsChosen(item)) ToOrder();
    }

    void Pick(BoardItem item)
    {
        if (item == null) return;
        switch (item.What)
        {
            case BoardItem.Kind.Subject:
                if (!SubjectCatalog.Cleared((SubjectId)item.Index)) { Deny(item, SubjectCatalog.Of((SubjectId)item.Index).Clearance); return; }
                if (subject == item.Index) { item.Nudge(20f); return; }
                subject = item.Index;
                UiSounds.Page();
                Repaint(true);
                break;
            case BoardItem.Kind.Protocol:
                if (!SubjectCatalog.Cleared((Protocol)item.Index)) { Deny(item, SubjectCatalog.Of((Protocol)item.Index).Clearance); return; }
                if (protocol == item.Index) { item.Nudge(20f); return; }
                protocol = item.Index;
                UiSounds.Page();
                Repaint(true);
                break;
            case BoardItem.Kind.Order:
                if (stamped >= 0f) return;
                Loadout.Chosen = Subject;
                lastProtocol = protocol;
                Begin?.Invoke(Subject, Protocol);
                break;
            case BoardItem.Kind.Training: Training?.Invoke(); break;
            case BoardItem.Kind.Upgrades: Upgrades?.Invoke(); break;
            case BoardItem.Kind.Files: Files?.Invoke(); break;
            case BoardItem.Kind.Back: Back?.Invoke(); break;
        }
    }

    void Deny(BoardItem item, string clearance)
    {
        var node = UpgradeCatalog.Get(clearance);
        Say($"<color={FacilityUi.RedHex}>{Loc.T("ACCESS DENIED.")} {(node != null && ResearchProgress.Visible(node) ? Loc.F("AUTHORIZE {0} IN THE RESEARCH GRID.", node.Name) : Loc.T("CLEARANCE NOT ON FILE."))}</color>");
        item.Nudge(90f);
        UiSounds.Buzz();
    }

    public void Say(string text)
    {
        notice = text;
        noticeUntil = Time.unscaledTime + 3f;
    }

    // ---------------------------------------------------------------- the work order

    /// <summary>The stamp comes down on it.</summary>
    public IEnumerator Certify()
    {
        stamped = 0f;
        stamp.enabled = true;
        for (float t = 0f; t < 1f;)
        {
            t = Mathf.Min(1f, t + Time.unscaledDeltaTime / 0.13f);
            stamp.transform.localScale = stampSize * Mathf.Lerp(1.9f, 1f, t * t);
            Ink(t * t);
            yield return null;
        }
        UiSounds.Stamp();
        Item(BoardItem.Kind.Order, 0).Nudge(26f);
        yield return new WaitForSecondsRealtime(0.45f);
    }

    /// <summary>It could not be done after all.</summary>
    public void Withdraw(string why)
    {
        stamped = -1f;
        stamp.enabled = false;
        Say($"<color={FacilityUi.RedHex}>{why}</color>");
    }

    void Ink(float amount)
    {
        stamp.GetPropertyBlock(block);
        block.SetColor("_BaseColor", new Color(0.55f, 0.05f, 0.04f, 0.92f * amount));
        stamp.SetPropertyBlock(block);
    }

    /// <summary>Where the eyes are when the still is all they see.</summary>
    public (Vector3 position, Quaternion rotation, float fov) IntoTheStill()
    {
        const float up = 34f;
        float far = still.bounds.size.y * 0.5f / Mathf.Tan(up * 0.5f * Mathf.Deg2Rad) * 0.82f;
        return (still.bounds.center - transform.forward * far, Quaternion.LookRotation(transform.forward, Vector3.up), up);
    }

    // ---------------------------------------------------------------- what is on it

    string Prompt()
    {
        if (focus == null) return "";
        switch (focus.What)
        {
            case BoardItem.Kind.Subject:
                return SubjectCatalog.Cleared((SubjectId)focus.Index) ? Loc.F("ASSIGN {0}", SubjectCatalog.Of((SubjectId)focus.Index).Designation) : Loc.T("CLEARANCE REQUIRED");
            case BoardItem.Kind.Protocol:
                return SubjectCatalog.Cleared((Protocol)focus.Index) ? Loc.F("ASSIGN THE {0} PROTOCOL", Loc.T(SubjectCatalog.Of((Protocol)focus.Index).Short)) : Loc.T("CLEARANCE REQUIRED");
            case BoardItem.Kind.Order: return Loc.F("BEGIN: {0} / {1}", SubjectCatalog.Of(Subject).Designation, Loc.T(SubjectCatalog.Of(Protocol).Short));
            case BoardItem.Kind.Training: return Loc.T("GO THROUGH A RUN STEP BY STEP");
            case BoardItem.Kind.Upgrades: return Loc.T("OPEN THE RESEARCH GRID");
            case BoardItem.Kind.Files: return Loc.T("READ THE SCP FILES");
            default: return Loc.T("BACK TO THE MAIN MENU");
        }
    }

    /// <summary>The pairing that is looked at: the photograph or card under the pointer with the picked other half.</summary>
    (SubjectId, Protocol) Shown() =>
        ((SubjectId)(focus != null && focus.What == BoardItem.Kind.Subject ? focus.Index : subject), (Protocol)(focus != null && focus.What == BoardItem.Kind.Protocol ? focus.Index : protocol));

    public void Repaint() => Repaint(false);

    void Repaint(bool anew)
    {
        foreach (var i in items)
        {
            switch (i.What)
            {
                case BoardItem.Kind.Subject:
                    var s = SubjectCatalog.Of((SubjectId)i.Index);
                    bool known = SubjectCatalog.Cleared(s.Id);
                    i.Picked = i.Index == subject;
                    i.Write(0, known ? s.Designation : "");
                    i.Write(1, known ? $"<color={(s.ObjectClass == "KETER" ? Red : Soft)}>{s.ObjectClass}</color>" : "");
                    i.Show(known && i.Index < portraits.Length ? portraits[i.Index] : null, !known);
                    break;
                case BoardItem.Kind.Protocol:
                    var p = SubjectCatalog.Of((Protocol)i.Index);
                    bool cleared = SubjectCatalog.Cleared(p.Id);
                    i.Picked = i.Index == protocol;
                    i.Write(0, $"{i.Index + 1}");
                    i.Write(1, cleared ? Loc.T(p.Short) : "");
                    i.Write(2, cleared ? $"{p.Cam}\n{Loc.T(p.Chamber)}" : "");
                    i.Show(null, !cleared);
                    break;
                case BoardItem.Kind.Order:
                    i.Write(0, Loc.T("WORK ORDER"));
                    i.Write(1, $"<color={Soft}>{Loc.T("SUBJECT")}</color>\n{SubjectCatalog.Of(Subject).Designation}\n<color={Soft}>{Loc.T("PROTOCOL")}</color>\n{Loc.T(SubjectCatalog.Of(Protocol).Short)}");
                    i.Write(2, Loc.T("BEGIN EXPERIMENT"));
                    break;
                case BoardItem.Kind.Training:
                    i.Write(0, Loc.T("TRAINING") + (ResearchProgress.TrainingSeen || ResearchProgress.Runs > 0 ? "" : $"\n<color={Red}>{Loc.T("START HERE")}</color>"));
                    break;
                case BoardItem.Kind.Upgrades:
                    int ready = ResearchProgress.AffordableCount();
                    i.Write(0, Loc.T("RESEARCH GRID") + (ready > 0 ? $"\n<color={Red}>{Loc.F("{0} READY", ready)}</color>" : ""));
                    break;
                case BoardItem.Kind.Files:
                    int unread = SubjectCatalog.Subjects.Where(x => SubjectCatalog.Cleared(x.Id)).Sum(x => ScpArchive.UnreadCount(x.Id));
                    i.Write(0, Loc.T("SCP FILES") + (unread > 0 ? $"\n<color={Red}>{Loc.F("{0} NEW", unread)}</color>" : ""));
                    break;
                default: i.Write(0, Loc.T("BACK")); break;
            }
        }
        PaintSheet();
        PaintRecord();
        Wind(anew);
    }

    Vector3 Local(Vector3 world, float off) { var p = transform.InverseTransformPoint(world); p.z = -off; return p; }

    void Wind(bool anew)
    {
        chosen.Join(anew, Local(Item(BoardItem.Kind.Subject, subject).Pin, 0.021f), Local(stillPin.position, 0.021f), Local(Item(BoardItem.Kind.Protocol, protocol).Pin, 0.021f));
        for (int i = 0; i < onFile.Length; i++)
        {
            int s = i % SubjectCatalog.SubjectCount, p = i / SubjectCatalog.SubjectCount;
            bool there = ResearchProgress.Sessions((SubjectId)s, (Protocol)p) > 0 && SubjectCatalog.Cleared((SubjectId)s) && SubjectCatalog.Cleared((Protocol)p);
            if (!there) { onFile[i].gameObject.SetActive(false); continue; }
            onFile[i].Join(false, Local(Item(BoardItem.Kind.Subject, s).Pin, 0.016f), Local(hubs[p].position, 0.016f), Local(Item(BoardItem.Kind.Protocol, p).Pin, 0.016f));
        }
    }

    void PaintSheet()
    {
        var (sid, pid) = Shown();
        var s = SubjectCatalog.Of(sid);
        var p = SubjectCatalog.Of(pid);
        bool known = SubjectCatalog.Cleared(sid), open = SubjectCatalog.Cleared(pid);
        int at = (int)pid * SubjectCatalog.SubjectCount + (int)sid;
        still.GetPropertyBlock(block);
        block.SetTexture("_BaseMap", known && open && at < stills.Length && stills[at] != null ? stills[at] : Texture2D.blackTexture);
        still.SetPropertyBlock(block);
        restricted.SetActive(!known || !open);

        string Bar = Loc.T("[REDACTED]");
        sheetTitle.text = Loc.F("CASE {0}", (known ? s.Code : "###") + "-" + (open ? p.Short.Substring(0, 1) : "#"));
        string Name(string what) => $"<color={Soft}>{Loc.T(what)}</color>  ";
        var sb = new StringBuilder();
        sb.AppendLine(Name("SUBJECT") + (known ? $"{s.Designation}, \"{Loc.T(s.Nickname)}\"" : Bar));
        sb.AppendLine(Name("PROTOCOL") + (open ? $"{Loc.T(p.Name)}, <nobr>{p.Cam}</nobr>" : Bar));
        if (!known || !open)
        {
            var node = UpgradeCatalog.Get(!open ? p.Clearance : s.Clearance);
            bool near = node != null && ResearchProgress.Visible(node);
            sb.AppendLine(Name("CLEARANCE") + (near ? $"{node.Name}, <color={Red}>{Loc.F("{0} KNOWLEDGE", FacilityUi.Num(node.Cost(0)))}</color>" : Bar));
            sb.Append($"\n{Loc.T(near ? "Authorize this clearance in the research grid: it clears a subject and its chamber together." : "Progress further through the research grid to declassify it.")}");
        }
        else
        {
            int sessions = ResearchProgress.Sessions(sid, pid);
            sb.AppendLine(Name("ON FILE") + (sessions > 0
                ? $"{Loc.F("{0} sessions", sessions)}, {Loc.F("{0}% of the file open", ScpArchive.Percent(sid))}"
                : $"<color={Red}>{Loc.T("Nothing. All that the first run of a new pairing gathers counts double.")}</color>"));
            sb.Append("\n" + Loc.T(sessions > 0 ? s.Notes[(int)pid] : focus != null && focus.What == BoardItem.Kind.Subject ? s.File : p.Summary));
        }
        sheet.text = sb.ToString();
    }

    /// <summary>The first four letters of a word: as much as a column of the record holds.</summary>
    static string Four(string word)
    {
        word = Loc.T(word);
        return word.Length > 4 ? word.Substring(0, 4) : word;
    }

    /// <summary>
    /// The cross-test record: how many sessions there are of every pairing, NEW where a cleared one has none yet, and in
    /// the last column how much of the subject's file is open.
    /// </summary>
    void PaintRecord()
    {
        // The columns stand where they are told: the typewriter's letters are not all as wide.
        const int first = 24, step = 15;
        var (shownS, shownP) = Shown();
        var sb = new StringBuilder($"<color={Soft}>");
        foreach (var p in SubjectCatalog.Protocols) sb.Append($"<pos={first + (int)p.Id * step}%>{(SubjectCatalog.Cleared(p.Id) ? Four(p.Short) : "####")}");
        sb.Append($"<pos={first + 4 * step}%>{Four("FILE")}</color>\n");
        foreach (var s in SubjectCatalog.Subjects)
        {
            bool known = SubjectCatalog.Cleared(s.Id);
            sb.Append(known ? s.Designation : $"<color={Soft}>SCP-###</color>");
            foreach (var p in SubjectCatalog.Protocols)
            {
                bool cleared = known && SubjectCatalog.Cleared(p.Id);
                int n = cleared ? ResearchProgress.Sessions(s.Id, p.Id) : 0;
                string cell = !cleared ? "-" : n > 0 ? n.ToString() : Loc.T("NEW");
                if (s.Id == shownS && p.Id == shownP) cell = $"<u>{cell}</u>";
                sb.Append($"<pos={first + (int)p.Id * step}%><color={(!cleared ? Soft : n > 0 ? "#1B1712" : Red)}>{cell}</color>");
            }
            sb.Append($"<pos={first + 4 * step}%>{(known ? $"<color={(ScpArchive.UnreadCount(s.Id) > 0 ? Red : Blue)}>{ScpArchive.Percent(s.Id)}%</color>" : "-")}\n");
        }
        record.text = sb.ToString();
    }
}
