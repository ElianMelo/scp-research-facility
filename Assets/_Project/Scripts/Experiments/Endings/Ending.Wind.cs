using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// How an ending is run by whoever watches it: the arrows up and down make it faster and slower, left winds it back and right on. A tap goes
// some seconds, and it winds for as long as the key is held. The scene itself is never played backwards, since it can't be: while it is
// wound back it stands still where it had got to, with the clock and every sound held, and what was seen until then is shown from the
// tape (EndingTape). Where the tape ends, the scene goes on by itself.
public abstract partial class Ending
{
    static readonly float[] Paces = { 0.25f, 0.5f, 0.75f, 1f, 1.5f, 2f, 3f, 4f };
    const int AsTold = 3;
    /// <summary>How far a tap goes, in seconds of the scene; and how fast the scene itself is run where there is no tape yet.</summary>
    const float Tap = 3f, Ahead = 4f;

    EndingTape tape;
    RawImage film;
    Material filmLook;
    int pace = AsTold, shots;
    /// <summary>What the clock was last set to: it is let alone for as long as nobody has touched the arrows.</summary>
    float paced = 1f;
    float told, head, owed, wound, winds;
    int winding;
    bool replaying;
    /// <summary>What the file is written on: out of the way while the scene is seen again.</summary>
    GameObject[] filed;
    RectTransform counter, counterBar, counterFill, keys;
    RawImage back, on, goes;
    TextMeshProUGUI count;
    string counted;
    float counterUntil;

    /// <summary>How fast the scene runs just now: whatever makes a sound of its own goes by it.</summary>
    protected float Rate => paced > 0f ? paced : 1f;

    void PrepareWinding(AudioListener ears)
    {
        tape = new EndingTape(picture.width, picture.height, ears, transform);
        film = new GameObject("Film", typeof(RectTransform)).AddComponent<RawImage>();
        film.rectTransform.SetParent(canvas, false);
        FacilityUi.Stretch(film.rectTransform);
        film.raycastTarget = false;
        film.enabled = false;
        var look = Resources.Load<Material>("EndingTape");
        if (look != null) film.material = filmLook = new Material(look);
    }

    /// <summary>At the bottom left, over everything: the counter with its bar, or the keys, whichever is asked for.</summary>
    void PrepareCounter()
    {
        counter = FacilityUi.Panel(canvas, "Counter", 64, 1004, 700, 42, Color.clear, false);
        back = Icon(counter, 0f, Vector2.left, 2);
        on = Icon(counter, 0f, Vector2.right, 2);
        goes = Icon(counter, 0f, Vector2.right, 1);
        count = FacilityUi.Text(counter, "Count", 44, 0, 660, 36, 26, TextAlignmentOptions.TopLeft);
        Outlined(count);
        counterBar = FacilityUi.Panel(counter, "Bar", 0, 38, 700, 4, new Color(0.42f, 0.66f, 0.48f, 0.25f), false);
        counterFill = FacilityUi.Panel(counterBar, "Fill", 0, 0, 0, 4, FacilityUi.Green, false);
        counter.gameObject.SetActive(false);

        keys = FacilityUi.Panel(canvas, "Arrows", 64, 1004, 900, 36, Color.clear, false);
        float x = Words(keys, 0f, "[");
        x = Key(keys, x, Vector2.up);
        x = Key(keys, x, Vector2.down);
        x = Words(keys, x, $"]  {Loc.T("SPEED")}") + 40f;
        x = Words(keys, x, "[");
        x = Key(keys, x, Vector2.left);
        x = Key(keys, x, Vector2.right);
        Words(keys, x, $"]  {Loc.T("BACK, FORWARD")}");
        keys.gameObject.SetActive(false);
    }

    static float Words(RectTransform row, float x, string words, float size = 26f)
    {
        var text = FacilityUi.Text(row, "Words", x, 0, 600, 36, size, TextAlignmentOptions.TopLeft);
        text.color = FacilityUi.Dim;
        text.text = words;
        Outlined(text);
        return x + text.GetPreferredValues(words, Mathf.Infinity, Mathf.Infinity).x;
    }

    static float Key(RectTransform row, float x, Vector2 way, float size = 26f)
    {
        var icon = Icon(row, x + 4f, way, 1, size);
        icon.color = FacilityUi.Dim;
        return x + 8f + icon.rectTransform.sizeDelta.x;
    }

    /// <summary>To be read on something pale as well.</summary>
    static void Outlined(TextMeshProUGUI text)
    {
        text.outlineWidth = 0.2f;
        text.outlineColor = new Color32(0, 0, 0, 220);
    }

    // The terminal's font has no arrows: these are cut to its own pixels, with a dark edge.
    static readonly System.Collections.Generic.Dictionary<(Vector2, int), Texture2D> icons = new System.Collections.Generic.Dictionary<(Vector2, int), Texture2D>();

    static RawImage Icon(RectTransform row, float x, Vector2 way, int many, float size = 26f)
    {
        const int Long = 5, High = 9, Edge = 1;
        bool upright = way.x == 0f;
        if (!icons.TryGetValue((way, many), out var look) || look == null)
        {
            int along = Long * many + 2 * Edge, across = High + 2 * Edge;
            bool Lit(int a, int c)
            {
                a -= Edge;
                c -= Edge;
                return a >= 0 && a < Long * many && c >= a % Long && c < High - a % Long;
            }
            look = new Texture2D(upright ? across : along, upright ? along : across, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int a = 0; a < along; a++)
                for (int c = 0; c < across; c++)
                {
                    bool near = false;
                    for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) near |= Lit(a + i, c + j);
                    int p = way.x + way.y > 0f ? a : along - 1 - a;
                    look.SetPixel(upright ? c : p, upright ? p : c, Lit(a, c) ? Color.white : new Color(0f, 0f, 0f, near ? 0.8f : 0f));
                }
            look.Apply();
            icons[(way, many)] = look;
        }
        float pixel = size / 13f;
        var icon = new GameObject("Arrow", typeof(RectTransform)).AddComponent<RawImage>();
        float wide = look.width * pixel, high = look.height * pixel;
        FacilityUi.Place(icon.rectTransform, row, x, size * 0.55f - high * 0.5f, wide, high);
        icon.texture = look;
        icon.color = FacilityUi.Green;
        icon.raycastTarget = false;
        return icon;
    }

    // ---------------------------------------------------------------- the keys

    void Wind(Keyboard keyboard)
    {
        bool runs = telling || replaying;
        int faster = (keyboard.upArrowKey.wasPressedThisFrame ? 1 : 0) - (keyboard.downArrowKey.wasPressedThisFrame ? 1 : 0);
        if (runs && faster != 0)
        {
            pace = Mathf.Clamp(pace + faster, 0, Paces.Length - 1);
            counterUntil = Time.unscaledTime + 2f;
        }

        int way = (keyboard.rightArrowKey.isPressed ? 1 : 0) - (keyboard.leftArrowKey.isPressed ? 1 : 0);
        if (keyboard.leftArrowKey.wasPressedThisFrame) owed = Mathf.Min(owed, 0f) - Tap;
        if (keyboard.rightArrowKey.wasPressedThisFrame) owed = Mathf.Max(owed, 0f) + Tap;
        // There is nothing further on than the file.
        if (!runs && (way > 0 || owed > 0f)) { way = 0; owed = 0f; }
        wound = way != 0 ? wound + Time.unscaledDeltaTime : 0f;
        winding = way != 0 ? way : owed < 0f ? -1 : owed > 0f ? 1 : 0;
        if (winding < 0 && !replaying)
        {
            if (tape.Count > 0 && told > 0.2f) Rewind();
            else (winding, owed) = (0, 0f);
        }
        Keep();

        // The report waits for whoever takes their time.
        if (run != null && (replaying || paced < 1f)) run.Prolong(Time.unscaledDeltaTime);
    }

    /// <summary>The clock, and the pitch of what the scene lets be heard, at the pace that is wanted.</summary>
    void Keep()
    {
        float want = replaying ? 0f : !telling ? 1f : winding > 0 ? Ahead : Paces[pace];
        if (want == paced) return;
        paced = Time.timeScale = want;
        if (want <= 0f) return;
        foreach (var v in voices) if (pitches.TryGetValue(v, out float own)) v.pitch = own * want;
        bed.pitch = want;
    }

    /// <summary>The scene stands still from here, and the tape is shown over it.</summary>
    void Rewind()
    {
        replaying = true;
        head = told;
        winds = 0f;
        own.enabled = false;
        tape.Deaf();
        AudioListener.pause = true;
        if (filed != null) foreach (var page in filed) page.SetActive(false);
    }

    /// <summary>The scene goes on where it was, or the file is there again.</summary>
    void Resume()
    {
        if (!replaying) return;
        replaying = false;
        film.enabled = false;
        own.enabled = !onFile;
        tape.Stop();
        AudioListener.pause = false;
        caption.text = onFile ? "" : live.said;
        label.text = onFile ? "" : live.label;
        if (filed != null) foreach (var page in filed) page.SetActive(true);
        if (onFile) { owed = 0f; winding = 0; pace = AsTold; held = 0f; hintUntil = 0f; }
        Keep();
    }

    (string said, string label) live;

    /// <summary>One frame from the tape, in real time.</summary>
    void Replay()
    {
        float dt = Mathf.Min(0.1f, Time.unscaledDeltaTime);
        // Faster the longer the key is held: a whole scene is wound back in about six seconds.
        float speed = winding != 0 ? winding * Mathf.Lerp(7f, 18f, Mathf.InverseLerp(0.8f, 3f, wound)) : Paces[pace];
        head += speed * dt;
        if (winding != 0) owed = Mathf.MoveTowards(owed, 0f, Mathf.Abs(speed) * dt);
        if (head <= 0f) { head = 0f; owed = Mathf.Max(0f, owed); }
        if (head >= told && speed > 0f) { Resume(); return; }

        winds = Mathf.MoveTowards(winds, winding, dt * 9f);
        var frame = tape.At(head, winding == 0 && speed < 0.99f, out var now, out var next, out float between);
        film.enabled = true;
        film.texture = now != null ? now : Texture2D.blackTexture;
        if (filmLook != null)
        {
            if (next != null) filmLook.SetTexture(NextId, next);
            filmLook.SetFloat(MixId, next != null ? between : 0f);
            filmLook.SetFloat(GrainId, frame == null ? 0f : frame.camera ? 2f : 1f);
            filmLook.SetFloat(WindId, winds);
            filmLook.SetFloat(ClockId, Time.unscaledTime % 600f);
            filmLook.SetFloat(CalmId, GameSettings.CalmLights.On ? 1f : 0f);
        }
        caption.text = frame != null ? frame.said : "";
        label.text = frame != null ? frame.label : "";
        // Held at its beginning it is still.
        tape.Run(head, head <= 0f && winding < 0 ? 0f : speed, head <= 0f ? 0f : winding != 0 ? 0.35f : 1f);
    }

    /// <summary>What is on the screen goes on the tape, with what is heard, before anything of it changes.</summary>
    void Film(float dt)
    {
        tape.Keep(told, shots, picture, sight, caption.text, label.text, camera00);
        told += dt;
        if (winding > 0) owed = Mathf.MoveTowards(owed, 0f, dt);
        tape.Hearing(told, Mathf.Max(0.01f, Time.timeScale), winding > 0 ? 0.35f : 1f);
        live = (caption.text, label.text);
    }

    static readonly int NextId = Shader.PropertyToID("_Next"), MixId = Shader.PropertyToID("_Mix"), GrainId = Shader.PropertyToID("_Grain"), WindId = Shader.PropertyToID("_Wind"), ClockId = Shader.PropertyToID("_Clock"), CalmId = Shader.PropertyToID("_Calm");

    // ---------------------------------------------------------------- what is seen of it

    /// <summary>The counter stands there for as long as the scene doesn't run as it would by itself, and two seconds more. The keys are named with the one for skipping.</summary>
    void Counter()
    {
        bool runs = telling || replaying;
        if (runs && (replaying || winding != 0 || pace != AsTold)) counterUntil = Mathf.Max(counterUntil, Time.unscaledTime + 2f);
        bool shown = runs && Time.unscaledTime < counterUntil, named = runs && !shown && Time.unscaledTime < hintUntil;
        if (counter.gameObject.activeSelf != shown) counter.gameObject.SetActive(shown);
        if (keys.gameObject.activeSelf != named) keys.gameObject.SetActive(named);
        if (!shown) return;
        back.enabled = winding < 0;
        on.enabled = winding > 0;
        goes.enabled = winding == 0;
        float at = replaying ? head : told;
        string text = $"{Clock(at)} / {Clock(told)}    {Paces[pace].ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)}x";
        if (text != counted) count.text = counted = text;
        counterFill.sizeDelta = new Vector2(700f * Mathf.Clamp01(at / Mathf.Max(0.01f, told)), 4f);
    }

    static string Clock(float seconds) => $"{(int)seconds / 60:00}:{(int)seconds % 60:00}";

    void NoTape()
    {
        if (tape == null) return;
        if (replaying) AudioListener.pause = false;
        if (paced != 1f) Time.timeScale = 1f;
        (replaying, paced) = (false, 1f);
        tape.Dispose();
        tape = null;
        if (filmLook != null) Destroy(filmLook);
    }
}
